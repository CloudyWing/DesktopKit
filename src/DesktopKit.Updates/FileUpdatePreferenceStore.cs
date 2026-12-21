using System.Text.Json;
using System.Text.Json.Serialization;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 把「自動檢查更新」與「下載方式」偏好存成 JSON 檔案的 <see cref="IUpdatePreferenceStore" /> 實作，供 App 選用。
/// </summary>
/// <remarks>
/// <para>
/// 檔案內容為 UTF-8 無 BOM 的縮排 JSON，例如 <c>{ "AutoCheckEnabled": true, "DownloadMode": "Manual" }</c>。
/// 尚未儲存下載方式時不寫入 <c>DownloadMode</c> 欄位。
/// 檔案不存在或內容損毀時，<see cref="LoadAutoCheckEnabled" /> 回傳 <see langword="true" />、
/// <see cref="LoadDownloadMode" /> 回傳 <see langword="null" />，並寫入記錄，
/// 不會改名、刪除或重寫該檔案，下一次儲存才會覆寫。
/// 檔案可解析但 <c>DownloadMode</c> 的值無法辨識（未知名稱、未定義的整數或型別不符）時，
/// 只有下載方式回傳 <see langword="null" />，<c>AutoCheckEnabled</c> 照常讀取，並寫入一筆記錄。
/// 儲存其中一項偏好時，會保留檔案中另一項已儲存的值。
/// </para>
/// <para>
/// 兩個讀取方法共用同一次讀檔的結果，連續讀取兩項偏好（如服務啟動時）只讀檔並記錄一次；
/// 每次儲存之後才會重新讀檔，因此執行期間由其他程式改動的檔案不會反映到讀取結果。
/// 讀取遇到 I/O 或權限失敗時不保留結果，下次讀取會重試。
/// </para>
/// <para>
/// App 已有自己的偏好格式時，可繼續註冊自己的 <see cref="IUpdatePreferenceStore" />。
/// </para>
/// </remarks>
public sealed partial class FileUpdatePreferenceStore : IUpdatePreferenceStore {
    /// <summary>
    /// 預設的偏好檔相對路徑。
    /// </summary>
    public const string DefaultRelativePath = "updates.json";

    // 下載方式寫入檔案的字串，以明確對照固定，不取自成員名稱；公開的列舉不加序列化屬性，避免影響 App 自己序列化它的結果。
    // 寫出（序列化選項）與讀取（DownloadModeNames）共用這份對照，成員被改名也不受影響。
    private static readonly (UpdateDownloadMode Value, string Name)[] DownloadModeMap = [
        (UpdateDownloadMode.Automatic, "Automatic"),
        (UpdateDownloadMode.Manual, "Manual")
    ];

    private static readonly JsonSerializerOptions SerializerOptions = new() {
        WriteIndented = true,
        Converters = { new FixedNameEnumJsonConverter<UpdateDownloadMode>(DownloadModeMap) }
    };

    private static readonly Dictionary<string, UpdateDownloadMode> DownloadModeNames = DownloadModeMap.ToDictionary(
        entry => entry.Name,
        entry => entry.Value,
        StringComparer.OrdinalIgnoreCase
    );

    private readonly AtomicFileStore store;
    private readonly string relativePath;
    private readonly ILogger<FileUpdatePreferenceStore> logger;
    private readonly SemaphoreSlim saveLock = new(1, 1);
    private readonly Lock cacheSync = new();
    private Preference? cachedPreference;
    private bool hasCachedPreference;
    private int cacheGeneration;

    /// <summary>
    /// 初始化檔案型更新偏好儲存體。
    /// </summary>
    /// <param name="store">原子檔案儲存。</param>
    /// <param name="relativePath">偏好檔相對於儲存根目錄的路徑。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentNullException"><paramref name="store" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="relativePath" /> 為空白。</exception>
    public FileUpdatePreferenceStore(
        AtomicFileStore store,
        string relativePath = DefaultRelativePath,
        ILogger<FileUpdatePreferenceStore>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        this.store = store;
        this.relativePath = relativePath;
        this.logger = logger ?? NullLogger<FileUpdatePreferenceStore>.Instance;
    }

    /// <inheritdoc />
    public bool LoadAutoCheckEnabled() {
        return Load()?.AutoCheckEnabled ?? true;
    }

    /// <inheritdoc />
    public Task SaveAutoCheckEnabledAsync(bool enabled, CancellationToken cancellationToken) {
        return SaveAsync(preference => preference.AutoCheckEnabled = enabled, cancellationToken);
    }

    /// <inheritdoc />
    public UpdateDownloadMode? LoadDownloadMode() {
        return Load()?.DownloadMode;
    }

    /// <inheritdoc />
    public Task SaveDownloadModeAsync(UpdateDownloadMode mode, CancellationToken cancellationToken) {
        return SaveAsync(preference => preference.DownloadMode = mode, cancellationToken);
    }

    private Preference? Load() {
        int generation;
        lock (cacheSync) {
            if (hasCachedPreference) {
                return cachedPreference;
            }

            generation = cacheGeneration;
        }

        FileReadResult read;
        try {
            read = store.Read(relativePath);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            LogReadFailed(exception, relativePath);
            return null;
        }

        Preference? preference = null;
        ConfigReadResult<Preference> result = read.Parse(Deserialize);
        switch (result.Status) {
            case ConfigReadStatus.Loaded:
                preference = result.Value;
                break;
            case ConfigReadStatus.NotFound:
                LogFileNotFound(relativePath);
                break;
            default:
                LogFileCorrupt(result.Error, relativePath);
                break;
        }

        // 讀檔期間發生過儲存時，這次的結果可能已過期，不放入快取。
        lock (cacheSync) {
            if (generation == cacheGeneration) {
                cachedPreference = preference;
                hasCachedPreference = true;
            }
        }

        return preference;
    }

    private void InvalidateCache() {
        lock (cacheSync) {
            cacheGeneration++;
            cachedPreference = null;
            hasCachedPreference = false;
        }
    }

    private async Task SaveAsync(Action<Preference> update, CancellationToken cancellationToken) {
        await saveLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            // 讀取失敗（鎖定、權限）時讓例外傳給呼叫端，與寫入失敗一致；內容不存在或損毀時從預設值重建。
            FileReadResult read = store.Read(relativePath);
            ConfigReadResult<Preference> existing = read.Parse(Deserialize);
            Preference preference = existing.Status == ConfigReadStatus.Loaded && existing.Value is not null
                ? existing.Value
                : new Preference();

            update(preference);
            byte[] content = JsonSerializer.SerializeToUtf8Bytes(preference, SerializerOptions);
            await store.WriteAsync(relativePath, content, null, cancellationToken).ConfigureAwait(false);
        } finally {
            InvalidateCache();
            saveLock.Release();
        }
    }

    private Preference Deserialize(byte[] content) {
        StoredPreference stored = JsonSerializer.Deserialize<StoredPreference>(content, SerializerOptions)
            ?? throw new InvalidDataException("更新偏好檔的內容是 null。");

        // 無法辨識的下載方式（未知名稱、未定義的整數、型別不符）只放棄這一項，不連帶丟棄同檔的其他偏好。
        return new Preference {
            AutoCheckEnabled = stored.AutoCheckEnabled,
            DownloadMode = ReadDownloadMode(stored.DownloadMode)
        };
    }

    private UpdateDownloadMode? ReadDownloadMode(JsonElement? element) {
        if (element is not { } value || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String) {
            if (value.GetString() is { } name && DownloadModeNames.TryGetValue(name, out UpdateDownloadMode mode)) {
                return mode;
            }
        } else if (value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out int number)
            && Enum.IsDefined((UpdateDownloadMode)number)
        ) {
            return (UpdateDownloadMode)number;
        }

        LogDownloadModeUnrecognized(value.ToString(), relativePath);
        return null;
    }

    [LoggerMessage(EventId = 101, Level = LogLevel.Information, Message = "更新偏好檔不存在，使用預設值：{Path}")]
    private partial void LogFileNotFound(string path);

    [LoggerMessage(EventId = 102, Level = LogLevel.Warning, Message = "更新偏好檔損毀，使用預設值：{Path}")]
    private partial void LogFileCorrupt(Exception? exception, string path);

    [LoggerMessage(EventId = 103, Level = LogLevel.Warning, Message = "讀取更新偏好檔失敗，使用預設值：{Path}")]
    private partial void LogReadFailed(Exception exception, string path);

    [LoggerMessage(EventId = 104, Level = LogLevel.Warning, Message = "更新偏好檔的下載方式 {Value} 無法辨識，下載方式使用預設值，其他偏好保留：{Path}")]
    private partial void LogDownloadModeUnrecognized(string value, string path);

    private sealed class StoredPreference {
        [JsonPropertyName("AutoCheckEnabled")]
        public bool AutoCheckEnabled { get; set; } = true;

        [JsonPropertyName("DownloadMode")]
        public JsonElement? DownloadMode { get; set; }
    }

    private sealed class Preference {
        [JsonPropertyName("AutoCheckEnabled")]
        public bool AutoCheckEnabled { get; set; } = true;

        [JsonPropertyName("DownloadMode")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public UpdateDownloadMode? DownloadMode { get; set; }
    }
}
