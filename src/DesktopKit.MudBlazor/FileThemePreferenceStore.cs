using System.Text.Json;
using System.Text.Json.Serialization;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 把主題偏好存成 JSON 檔案的 <see cref="IThemePreferenceStore" /> 實作，供 App 選用。
/// </summary>
/// <remarks>
/// <para>
/// 檔案內容為 UTF-8 無 BOM 的縮排 JSON，例如 <c>{ "Mode": "Dark" }</c>。
/// 檔案不存在、內容損毀或主題模式不是已定義的值時，<see cref="Load" /> 回傳 <see cref="ThemeMode.System" /> 並寫入記錄，
/// 不會改名、刪除或重寫該檔案，下一次 <see cref="SaveAsync" /> 才會覆寫。
/// </para>
/// <para>
/// App 已有自己的偏好格式時，可繼續註冊自己的 <see cref="IThemePreferenceStore" />。
/// </para>
/// </remarks>
public sealed partial class FileThemePreferenceStore : IThemePreferenceStore {
    /// <summary>
    /// 預設的偏好檔相對路徑。
    /// </summary>
    public const string DefaultRelativePath = "theme.json";

    // 主題模式寫入檔案的字串，以明確對照固定，不取自成員名稱；公開的列舉不加序列化屬性，避免影響 App 自己序列化它的結果。
    private static readonly (ThemeMode Value, string Name)[] ModeNames = [
        (ThemeMode.System, "System"),
        (ThemeMode.Light, "Light"),
        (ThemeMode.Dark, "Dark")
    ];

    private static readonly JsonSerializerOptions SerializerOptions = new() {
        WriteIndented = true,
        Converters = { new FixedNameEnumJsonConverter<ThemeMode>(ModeNames) }
    };

    private readonly AtomicFileStore store;
    private readonly string relativePath;
    private readonly ILogger<FileThemePreferenceStore> logger;

    /// <summary>
    /// 初始化檔案型主題偏好儲存體。
    /// </summary>
    /// <param name="store">原子檔案儲存。</param>
    /// <param name="relativePath">偏好檔相對於儲存根目錄的路徑。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentNullException"><paramref name="store" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="relativePath" /> 為空白。</exception>
    public FileThemePreferenceStore(
        AtomicFileStore store,
        string relativePath = DefaultRelativePath,
        ILogger<FileThemePreferenceStore>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        this.store = store;
        this.relativePath = relativePath;
        this.logger = logger ?? NullLogger<FileThemePreferenceStore>.Instance;
    }

    /// <inheritdoc />
    public ThemeMode Load() {
        FileReadResult read;
        try {
            read = store.Read(relativePath);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            LogReadFailed(exception, relativePath);
            return ThemeMode.System;
        }

        ConfigReadResult<ThemeMode> result = read.Parse(Deserialize);
        switch (result.Status) {
            case ConfigReadStatus.Loaded:
                return result.Value;
            case ConfigReadStatus.NotFound:
                LogFileNotFound(relativePath);
                return ThemeMode.System;
            default:
                LogFileCorrupt(result.Error, relativePath);
                return ThemeMode.System;
        }
    }

    /// <inheritdoc />
    public Task SaveAsync(ThemeMode mode, CancellationToken cancellationToken) {
        byte[] content = JsonSerializer.SerializeToUtf8Bytes(new Preference { Mode = mode }, SerializerOptions);
        return store.WriteAsync(relativePath, content, null, cancellationToken);
    }

    private static ThemeMode Deserialize(byte[] content) {
        Preference preference = JsonSerializer.Deserialize<Preference>(content, SerializerOptions)
            ?? throw new InvalidDataException("主題偏好檔的內容是 null。");
        if (!Enum.IsDefined(preference.Mode)) {
            throw new InvalidDataException("主題偏好檔含有未定義的主題模式。");
        }

        return preference.Mode;
    }

    [LoggerMessage(EventId = 3001, Level = LogLevel.Information, Message = "主題偏好檔不存在，使用預設值：{Path}")]
    private partial void LogFileNotFound(string path);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Warning, Message = "主題偏好檔損毀，使用預設值：{Path}")]
    private partial void LogFileCorrupt(Exception? exception, string path);

    [LoggerMessage(EventId = 3003, Level = LogLevel.Warning, Message = "讀取主題偏好檔失敗，使用預設值：{Path}")]
    private partial void LogReadFailed(Exception exception, string path);

    private sealed class Preference {
        [JsonPropertyName("Mode")]
        public ThemeMode Mode { get; set; }
    }
}
