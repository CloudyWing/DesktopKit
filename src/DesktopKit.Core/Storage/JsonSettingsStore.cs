using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 以 <see cref="AtomicFileStore" /> 為底層的泛型 JSON 設定儲存，提供缺檔預設值、樂觀並行與衝突時的重新讀取重試。
/// </summary>
/// <remarks>
/// <para>
/// 所有讀寫都經由 <see cref="AtomicFileStore" />。載入沒有副作用，檔案不存在時回傳預設值但不建立檔案，
/// 首次存檔才建立；內容損毀時只回報，不改名、不刪除、不重建。
/// </para>
/// <para>
/// 序列化選項由呼叫端傳入。磁碟、權限與鎖定造成的 I/O 例外原樣擲出，不視為損毀，也不重試。
/// </para>
/// </remarks>
/// <typeparam name="T">設定型別。</typeparam>
public sealed partial class JsonSettingsStore<T> where T : class {
    private readonly AtomicFileStore store;
    private readonly string relativePath;
    private readonly Func<T> createDefault;
    private readonly JsonSerializerOptions serializerOptions;
    private readonly Func<T, bool>? validate;
    private readonly string? backupRelativePath;
    private readonly int maxAttempts;
    private readonly Func<byte[]?>? factoryTemplate;
    private readonly VersioningPlan? versioning;
    private readonly JsonDocumentOptions documentOptions;
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 JSON 設定儲存，建構時不做任何 I/O。
    /// </summary>
    /// <param name="store">底層的原子檔案儲存。</param>
    /// <param name="relativePath">設定檔相對於 <paramref name="store" /> 根目錄的路徑。</param>
    /// <param name="createDefault">檔案不存在時建立預設值的函式，每次呼叫都應回傳新的執行個體。</param>
    /// <param name="options">選用設定；未傳入時使用預設值。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="store" />、<paramref name="createDefault" /> 或 <paramref name="options" /> 的
    /// <see cref="JsonSettingsStoreOptions{T}.SerializerOptions" /> 為 <see langword="null" />。
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="relativePath" /> 或備份路徑為空白、為絕對路徑或不在根目錄內，或兩者解析後相同；
    /// 版本欄位路徑為空或含空白的區段；升級步驟的目標版本或 <see cref="JsonSettingsVersioning.MissingVersionAs" /> 超出目前版本。
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="JsonSettingsStoreOptions{T}.MaxAttempts" /> 小於 1。</exception>
    public JsonSettingsStore(
        AtomicFileStore store,
        string relativePath,
        Func<T> createDefault,
        JsonSettingsStoreOptions<T>? options = null,
        ILogger<JsonSettingsStore<T>>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(createDefault);

        options ??= new JsonSettingsStoreOptions<T>();
        ArgumentNullException.ThrowIfNull(options.SerializerOptions, nameof(options.SerializerOptions));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxAttempts, 1, nameof(options.MaxAttempts));

        string fullPath = store.ResolveRelativePath(relativePath);
        if (options.BackupRelativePath is not null) {
            string backupPath = store.ResolveRelativePath(options.BackupRelativePath);
            StringComparison comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            if (string.Equals(fullPath, backupPath, comparison)) {
                throw new ArgumentException("備份路徑不可等於設定檔路徑。", nameof(options));
            }
        }

        VersioningPlan? plan = options.Versioning is null ? null : VersioningPlan.Create(options.Versioning, nameof(options));

        this.store = store;
        this.relativePath = relativePath;
        this.createDefault = createDefault;
        serializerOptions = new JsonSerializerOptions(options.SerializerOptions);
        validate = options.Validate;
        backupRelativePath = options.BackupRelativePath;
        maxAttempts = options.MaxAttempts;
        factoryTemplate = options.FactoryTemplate;
        versioning = plan;
        documentOptions = new JsonDocumentOptions {
            CommentHandling = serializerOptions.ReadCommentHandling,
            AllowTrailingCommas = serializerOptions.AllowTrailingCommas,
            MaxDepth = serializerOptions.MaxDepth
        };
        this.logger = logger ?? NullLogger<JsonSettingsStore<T>>.Instance;
    }

    /// <summary>
    /// 載入設定。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 檔案不存在時回傳 <see cref="JsonSettingsLoadStatus.NotFound" /> 與預設值，不建立檔案。
    /// 內容無法解析、為 JSON <c>null</c> 或驗證失敗時回傳 <see cref="JsonSettingsLoadStatus.Corrupt" />，
    /// 此時 <see cref="JsonSettingsLoadResult{T}.Value" /> 為 <see langword="null" />，檔案不動；
    /// 要覆寫損毀的檔案時，以 <c>SaveAsync(value, result.Sha256)</c> 明示覆寫。
    /// </para>
    /// <para>
    /// 設定 <see cref="JsonSettingsStoreOptions{T}.Versioning" /> 時，較舊版本的檔案依序升級並寫回（<see cref="JsonSettingsLoadStatus.Migrated" />）；
    /// 升級失敗（<see cref="JsonSettingsLoadStatus.MigrationFailed" />）與版本高於目前版本
    /// （<see cref="JsonSettingsLoadStatus.UnsupportedVersion" />）只回報，原檔不動。
    /// 設定 <see cref="JsonSettingsStoreOptions{T}.FactoryTemplate" /> 時，檔案不存在會由範本建立
    /// （<see cref="JsonSettingsLoadStatus.CreatedFromTemplate" />）。寫回與建立遇到衝突時重新讀取，
    /// 在 <see cref="JsonSettingsStoreOptions{T}.MaxAttempts" /> 內仍衝突則回傳 <see cref="JsonSettingsLoadStatus.Conflict" />。
    /// </para>
    /// </remarks>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>載入結果。</returns>
    /// <exception cref="IOException">檔案被鎖定或發生其他 I/O 錯誤。</exception>
    /// <exception cref="UnauthorizedAccessException">沒有讀取權限。</exception>
    /// <exception cref="InvalidDataException">出廠範本無效（無法解析、版本不符或未通過驗證）。</exception>
    /// <exception cref="InvalidOperationException">預設值函式回傳 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">呼叫端取消。</exception>
    public Task<JsonSettingsLoadResult<T>> LoadAsync(CancellationToken cancellationToken = default) {
        return LoadCoreAsync(cancellationToken);
    }

    /// <summary>
    /// 以單次嘗試存檔，衝突時回傳結果而不重試。
    /// </summary>
    /// <remarks>
    /// <paramref name="expectedSha256" /> 直接取自 <see cref="JsonSettingsLoadResult{T}.Sha256" />，
    /// 語意與 <see cref="AtomicWriteOptions.ExpectedSha256" /> 不同。為 <see langword="null" /> 代表載入當時檔案不存在，
    /// 此次存檔只在檔案仍不存在時建立；檔案已存在時回傳 <see cref="JsonSettingsSaveStatus.Conflict" />。
    /// 非 <see langword="null" /> 時，檔案目前的雜湊必須與其相符才會寫入。
    /// </remarks>
    /// <param name="value">要存入的設定。</param>
    /// <param name="expectedSha256">載入時取得的檔案雜湊；檔案不存在時為 <see langword="null" />。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>存檔結果。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value" /> 為 <see langword="null" />。</exception>
    /// <exception cref="IOException">磁碟、鎖定或其他 I/O 錯誤。</exception>
    /// <exception cref="UnauthorizedAccessException">沒有寫入權限。</exception>
    /// <exception cref="InvalidOperationException">
    /// 設定 <see cref="JsonSettingsStoreOptions{T}.Versioning" /> 時，<typeparamref name="T" /> 沒有序列化為 JSON 物件，
    /// 或版本欄位路徑中的中介節點不是 JSON 物件，無法寫入版本欄位。
    /// </exception>
    /// <exception cref="OperationCanceledException">呼叫端取消。</exception>
    public Task<JsonSettingsSaveResult<T>> SaveAsync(
        T value,
        string? expectedSha256,
        CancellationToken cancellationToken = default
    ) {
        if (value is null) {
            return Task.FromException<JsonSettingsSaveResult<T>>(new ArgumentNullException(nameof(value)));
        }

        return SaveCoreAsync(value, expectedSha256, 1, cancellationToken);
    }

    /// <summary>
    /// 讀取目前設定並套用變更，存檔衝突時重新讀取、重新套用，直到成功或用盡嘗試次數。
    /// </summary>
    /// <remarks>
    /// <paramref name="apply" /> 收到的是每一輪重新載入的新執行個體，可就地修改後回傳同一個執行個體；
    /// 回傳 <see langword="null" /> 代表不需要變更，結果為 <see cref="JsonSettingsSaveStatus.Unchanged" />，不寫入。
    /// 檔案不存在時收到預設值，並以只在檔案不存在時建立的方式存檔。
    /// 委派在讀寫閘門之外同步呼叫，不應在其中執行長時間工作；擲出的例外原樣擲出，不寫入。
    /// 檔案無法讀取（損毀、遷移失敗、版本高於已知）時回傳 <see cref="JsonSettingsSaveStatus.Unreadable" />，不呼叫委派。
    /// 同一處理序內的並行呼叫靠樂觀並行與重試收斂，高度競爭下可能用盡嘗試次數而回傳 <see cref="JsonSettingsSaveStatus.Conflict" />。
    /// </remarks>
    /// <param name="apply">套用變更的函式。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>更新結果。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="apply" /> 為 <see langword="null" />。</exception>
    /// <exception cref="IOException">磁碟、鎖定或其他 I/O 錯誤。</exception>
    /// <exception cref="UnauthorizedAccessException">沒有讀寫權限。</exception>
    /// <exception cref="InvalidDataException">出廠範本無效（無法解析、版本不符或未通過驗證）。</exception>
    /// <exception cref="InvalidOperationException">
    /// 預設值函式回傳 <see langword="null" />；或設定 <see cref="JsonSettingsStoreOptions{T}.Versioning" /> 時，
    /// <typeparamref name="T" /> 沒有序列化為 JSON 物件，或版本欄位路徑中的中介節點不是 JSON 物件，無法寫入版本欄位。
    /// </exception>
    /// <exception cref="OperationCanceledException">呼叫端取消。</exception>
    public async Task<JsonSettingsSaveResult<T>> UpdateAsync(
        Func<T, T?> apply,
        CancellationToken cancellationToken = default
    ) {
        ArgumentNullException.ThrowIfNull(apply);

        string? lastConflictSha256 = null;
        for (int attempt = 1; attempt <= maxAttempts; attempt++) {
            JsonSettingsLoadResult<T> load = await LoadCoreAsync(cancellationToken).ConfigureAwait(false);
            switch (load.Status) {
                case JsonSettingsLoadStatus.Conflict:
                    return new JsonSettingsSaveResult<T> {
                        Status = JsonSettingsSaveStatus.Conflict,
                        Sha256 = load.Sha256,
                        Attempts = attempt
                    };
                case JsonSettingsLoadStatus.Loaded:
                case JsonSettingsLoadStatus.NotFound:
                case JsonSettingsLoadStatus.Migrated:
                case JsonSettingsLoadStatus.CreatedFromTemplate:
                    break;
                default:
                    return new JsonSettingsSaveResult<T> {
                        Status = JsonSettingsSaveStatus.Unreadable,
                        Sha256 = load.Sha256,
                        Error = load.Error,
                        Attempts = attempt
                    };
            }

            // 上列四種狀態必定帶有值。
            T current = load.Value!;
            T? next = apply(current);
            if (next is null) {
                return new JsonSettingsSaveResult<T> {
                    Status = JsonSettingsSaveStatus.Unchanged,
                    Value = current,
                    Sha256 = load.Sha256,
                    Attempts = attempt
                };
            }

            JsonSettingsSaveResult<T> save = await SaveCoreAsync(next, load.Sha256, attempt, cancellationToken)
                .ConfigureAwait(false);
            if (save.Status != JsonSettingsSaveStatus.Conflict) {
                return save;
            }

            lastConflictSha256 = save.Sha256;
            LogConflictRetry(attempt, maxAttempts, relativePath);
        }

        return new JsonSettingsSaveResult<T> {
            Status = JsonSettingsSaveStatus.Conflict,
            Sha256 = lastConflictSha256,
            Attempts = maxAttempts
        };
    }

    private async Task<JsonSettingsLoadResult<T>> LoadCoreAsync(CancellationToken cancellationToken) {
        JsonSettingsLoadResult<T> result = new() { Status = JsonSettingsLoadStatus.Conflict };
        for (int attempt = 1; attempt <= maxAttempts; attempt++) {
            FileReadResult read = await store.ReadAsync(relativePath, cancellationToken).ConfigureAwait(false);
            result = read.Exists
                ? await LoadExistingAsync(read, cancellationToken).ConfigureAwait(false)
                : await LoadMissingAsync(cancellationToken).ConfigureAwait(false);
            if (result.Status != JsonSettingsLoadStatus.Conflict) {
                return result;
            }
        }

        return result;
    }

    private async Task<JsonSettingsLoadResult<T>> LoadMissingAsync(CancellationToken cancellationToken) {
        byte[]? template = factoryTemplate?.Invoke();
        if (template is null) {
            return new JsonSettingsLoadResult<T> {
                Status = JsonSettingsLoadStatus.NotFound,
                Value = CreateDefaultValue()
            };
        }

        (T value, byte[] content, int? version) = PrepareTemplate(template);
        AtomicWriteResult written = await store.WriteAsync(
            relativePath,
            content,
            new AtomicWriteOptions { CreateOnly = true },
            cancellationToken
        ).ConfigureAwait(false);
        if (written.Status != AtomicWriteStatus.Saved) {
            return new JsonSettingsLoadResult<T> { Status = JsonSettingsLoadStatus.Conflict, Sha256 = written.Sha256 };
        }

        LogCreatedFromTemplate(relativePath);
        return new JsonSettingsLoadResult<T> {
            Status = JsonSettingsLoadStatus.CreatedFromTemplate,
            Value = value,
            Sha256 = written.Sha256,
            FileVersion = version
        };
    }

    private (T Value, byte[] Content, int? Version) PrepareTemplate(byte[] template) {
        try {
            if (versioning is not { } plan) {
                return (DeserializeAndValidate(template), template, null);
            }

            TemplateDocument document = ParseDocument(template, plan);
            if (document.Version > plan.CurrentVersion) {
                throw new NotSupportedException($"範本的版本 {document.Version} 高於目前版本 {plan.CurrentVersion}。");
            }

            if (document.Version == plan.CurrentVersion) {
                return (DeserializeAndValidate(template), template, document.Version);
            }

            byte[] migrated = MigrateToCurrent(document, plan);
            return (DeserializeAndValidate(migrated), migrated, document.Version);
        } catch (Exception exception) when (exception is not OperationCanceledException) {
            throw new InvalidDataException("出廠範本無效，未建立設定檔。", exception);
        }
    }

    private async Task<JsonSettingsLoadResult<T>> LoadExistingAsync(FileReadResult read, CancellationToken cancellationToken) {
        if (versioning is not { } plan) {
            return ParseCurrent(read, null);
        }

        ConfigReadResult<TemplateDocument> parsed = read.Parse(content => ParseDocument(content, plan));
        if (parsed.Status != ConfigReadStatus.Loaded || parsed.Value is null) {
            return Corrupt(parsed.Sha256, parsed.Error ?? new InvalidDataException("設定內容無法解析。"), null);
        }

        TemplateDocument document = parsed.Value;
        if (document.Version > plan.CurrentVersion) {
            NotSupportedException error = new($"設定檔的版本 {document.Version} 高於目前認得的版本 {plan.CurrentVersion}。");
            LogUnsupportedVersion(relativePath, document.Version, plan.CurrentVersion);
            return new JsonSettingsLoadResult<T> {
                Status = JsonSettingsLoadStatus.UnsupportedVersion,
                Sha256 = read.Sha256,
                Error = error,
                FileVersion = document.Version
            };
        }

        if (document.Version == plan.CurrentVersion) {
            return ParseCurrent(read, document.Version);
        }

        T value;
        byte[] migrated;
        try {
            migrated = MigrateToCurrent(document, plan);
            value = DeserializeAndValidate(migrated);
        } catch (Exception exception) when (exception is not OperationCanceledException) {
            LogMigrationFailed(exception, relativePath);
            return new JsonSettingsLoadResult<T> {
                Status = JsonSettingsLoadStatus.MigrationFailed,
                Sha256 = read.Sha256,
                Error = exception,
                FileVersion = document.Version
            };
        }

        AtomicWriteResult written = await store.WriteAsync(
            relativePath,
            migrated,
            new AtomicWriteOptions { ExpectedSha256 = read.Sha256, BackupRelativePath = backupRelativePath },
            cancellationToken
        ).ConfigureAwait(false);
        if (written.Status != AtomicWriteStatus.Saved) {
            return new JsonSettingsLoadResult<T> { Status = JsonSettingsLoadStatus.Conflict, Sha256 = written.Sha256 };
        }

        LogMigrated(relativePath, document.Version, plan.CurrentVersion);
        return new JsonSettingsLoadResult<T> {
            Status = JsonSettingsLoadStatus.Migrated,
            Value = value,
            Sha256 = written.Sha256,
            FileVersion = document.Version
        };
    }

    private JsonSettingsLoadResult<T> ParseCurrent(FileReadResult read, int? fileVersion) {
        ConfigReadResult<T> parsed = read.Parse(Deserialize);
        if (parsed.Status != ConfigReadStatus.Loaded || parsed.Value is null) {
            return Corrupt(parsed.Sha256, parsed.Error ?? new InvalidDataException("設定內容無法解析。"), fileVersion);
        }

        T value = parsed.Value;
        if (validate is not null && !validate(value)) {
            return Corrupt(read.Sha256, new InvalidDataException("設定內容未通過驗證。"), fileVersion);
        }

        return new JsonSettingsLoadResult<T> {
            Status = JsonSettingsLoadStatus.Loaded,
            Value = value,
            Sha256 = read.Sha256,
            FileVersion = fileVersion
        };
    }

    private JsonSettingsLoadResult<T> Corrupt(string? sha256, Exception error, int? fileVersion) {
        LogCorrupt(error, relativePath);
        return new JsonSettingsLoadResult<T> {
            Status = JsonSettingsLoadStatus.Corrupt,
            Sha256 = sha256,
            Error = error,
            FileVersion = fileVersion
        };
    }

    private TemplateDocument ParseDocument(byte[] content, VersioningPlan plan) {
        ReadOnlySpan<byte> span = content;
        if (span.StartsWith(Utf8Bom)) {
            span = span[Utf8Bom.Length..];
        }

        JsonNodeOptions nodeOptions = new() { PropertyNameCaseInsensitive = serializerOptions.PropertyNameCaseInsensitive };
        if (JsonNode.Parse(span, nodeOptions, documentOptions) is not JsonObject root) {
            throw new InvalidDataException("設定內容的根必須是 JSON 物件。");
        }

        return new TemplateDocument(root, ReadVersion(root, plan));
    }

    private static int ReadVersion(JsonObject root, VersioningPlan plan) {
        IReadOnlyList<string> path = plan.VersionPath;
        JsonObject current = root;
        for (int i = 0; i < path.Count - 1; i++) {
            // 欄位不存在才算缺少版本；欄位存在但為 JSON null 或不是物件，屬於無效內容。
            if (!current.TryGetPropertyValue(path[i], out JsonNode? child)) {
                return MissingVersion(plan);
            }

            current = child as JsonObject ?? throw new InvalidDataException($"版本欄位路徑中的「{path[i]}」不是 JSON 物件。");
        }

        if (!current.TryGetPropertyValue(path[^1], out JsonNode? node)) {
            return MissingVersion(plan);
        }

        if (node is JsonValue value && value.TryGetValue(out int version) && version >= 0) {
            return version;
        }

        throw new InvalidDataException("版本欄位必須是非負整數。");
    }

    private static int MissingVersion(VersioningPlan plan) {
        return plan.MissingVersionAs ?? throw new InvalidDataException("設定內容缺少版本欄位。");
    }

    private byte[] MigrateToCurrent(TemplateDocument document, VersioningPlan plan) {
        int version = document.Version;
        while (version < plan.CurrentVersion) {
            if (!plan.Steps.TryGetValue(version, out (int To, Action<JsonObject> Migrate) step)) {
                throw new InvalidOperationException($"沒有從版本 {version} 開始的升級步驟。");
            }

            step.Migrate(document.Root);
            SetVersion(document.Root, plan.VersionPath, step.To);
            version = step.To;
        }

        return JsonSerializer.SerializeToUtf8Bytes(document.Root, serializerOptions);
    }

    private static void SetVersion(JsonObject root, IReadOnlyList<string> path, int version) {
        JsonObject current = root;
        for (int i = 0; i < path.Count - 1; i++) {
            JsonNode? child = current[path[i]];
            if (child is null) {
                JsonObject created = new(root.Options);
                current[path[i]] = created;
                current = created;
            } else {
                current = child as JsonObject
                    ?? throw new InvalidOperationException($"版本欄位路徑中的「{path[i]}」不是 JSON 物件。");
            }
        }

        current[path[^1]] = version;
    }

    private T DeserializeAndValidate(byte[] content) {
        T value = Deserialize(content);
        if (validate is not null && !validate(value)) {
            throw new InvalidDataException("設定內容未通過驗證。");
        }

        return value;
    }

    private T CreateDefaultValue() {
        return createDefault() ?? throw new InvalidOperationException("預設值函式不可回傳 null。");
    }

    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    private T Deserialize(byte[] content) {
        ReadOnlySpan<byte> span = content;
        if (span.StartsWith(Utf8Bom)) {
            span = span[Utf8Bom.Length..];
        }

        return JsonSerializer.Deserialize<T>(span, serializerOptions)
            ?? throw new InvalidDataException("設定內容為 JSON null。");
    }

    private async Task<JsonSettingsSaveResult<T>> SaveCoreAsync(
        T value,
        string? expectedSha256,
        int attempts,
        CancellationToken cancellationToken
    ) {
        if (validate is not null && !validate(value)) {
            return new JsonSettingsSaveResult<T> {
                Status = JsonSettingsSaveStatus.ValidationFailed,
                Value = value,
                Attempts = attempts
            };
        }

        byte[] content = Serialize(value);
        AtomicWriteOptions writeOptions = expectedSha256 is null
            ? new AtomicWriteOptions { CreateOnly = true }
            : new AtomicWriteOptions { ExpectedSha256 = expectedSha256, BackupRelativePath = backupRelativePath };
        AtomicWriteResult result = await store.WriteAsync(relativePath, content, writeOptions, cancellationToken)
            .ConfigureAwait(false);

        return result.Status switch {
            AtomicWriteStatus.Saved => new JsonSettingsSaveResult<T> {
                Status = JsonSettingsSaveStatus.Saved,
                Value = value,
                Sha256 = result.Sha256,
                Attempts = attempts
            },
            AtomicWriteStatus.Conflict => new JsonSettingsSaveResult<T> {
                Status = JsonSettingsSaveStatus.Conflict,
                Sha256 = result.Sha256,
                Attempts = attempts
            },
            _ => new JsonSettingsSaveResult<T> {
                Status = JsonSettingsSaveStatus.ValidationFailed,
                Value = value,
                Attempts = attempts
            }
        };
    }

    private byte[] Serialize(T value) {
        if (versioning is not { } plan) {
            return JsonSerializer.SerializeToUtf8Bytes(value, serializerOptions);
        }

        // 版本欄位由引擎寫入，覆蓋設定型別自身的同名屬性，下次讀取時不會重新升級。
        if (JsonSerializer.SerializeToNode(value, serializerOptions) is not JsonObject root) {
            throw new InvalidOperationException($"設定型別 {typeof(T).Name} 必須序列化為 JSON 物件，才能寫入版本欄位。");
        }

        SetVersion(root, plan.VersionPath, plan.CurrentVersion);
        return JsonSerializer.SerializeToUtf8Bytes(root, serializerOptions);
    }

    [LoggerMessage(EventId = 2201, Level = LogLevel.Warning, Message = "設定檔內容無法使用，已保留原檔不動：{Path}")]
    private partial void LogCorrupt(Exception exception, string path);

    [LoggerMessage(EventId = 2202, Level = LogLevel.Debug, Message = "設定檔更新衝突，重新讀取後重試（第 {Attempt} 次，上限 {MaxAttempts}）：{Path}")]
    private partial void LogConflictRetry(int attempt, int maxAttempts, string path);

    [LoggerMessage(EventId = 2203, Level = LogLevel.Warning, Message = "設定檔升級失敗，已保留原檔不動：{Path}")]
    private partial void LogMigrationFailed(Exception exception, string path);

    [LoggerMessage(EventId = 2204, Level = LogLevel.Warning, Message = "設定檔版本 {FileVersion} 高於目前認得的版本 {CurrentVersion}，已保留原檔不動：{Path}")]
    private partial void LogUnsupportedVersion(string path, int fileVersion, int currentVersion);

    [LoggerMessage(EventId = 2205, Level = LogLevel.Information, Message = "設定檔已由版本 {FromVersion} 升級到版本 {ToVersion}：{Path}")]
    private partial void LogMigrated(string path, int fromVersion, int toVersion);

    [LoggerMessage(EventId = 2206, Level = LogLevel.Information, Message = "設定檔不存在，已由出廠範本建立：{Path}")]
    private partial void LogCreatedFromTemplate(string path);

    private sealed record TemplateDocument(JsonObject Root, int Version);

    private sealed class VersioningPlan {
        private VersioningPlan(
            int currentVersion,
            IReadOnlyList<string> versionPath,
            int? missingVersionAs,
            Dictionary<int, (int To, Action<JsonObject> Migrate)> steps
        ) {
            CurrentVersion = currentVersion;
            VersionPath = versionPath;
            MissingVersionAs = missingVersionAs;
            Steps = steps;
        }

        public int CurrentVersion { get; }

        public IReadOnlyList<string> VersionPath { get; }

        public int? MissingVersionAs { get; }

        public Dictionary<int, (int To, Action<JsonObject> Migrate)> Steps { get; }

        public static VersioningPlan Create(JsonSettingsVersioning source, string paramName) {
            string[] path = [.. source.VersionPath ?? []];
            if (path.Length == 0 || path.Any(string.IsNullOrWhiteSpace)) {
                throw new ArgumentException("版本欄位路徑至少要有一段，且每一段都不可為空白。", paramName);
            }

            if (source.MissingVersionAs is { } missing && (missing < 0 || missing > source.CurrentVersion)) {
                throw new ArgumentException("缺少版本欄位時視為的版本必須介於 0 與目前版本之間。", paramName);
            }

            Dictionary<int, (int To, Action<JsonObject> Migrate)> steps = [];
            foreach ((int fromVersion, int toVersion, Action<JsonObject> migrate) in source.Steps) {
                if (toVersion > source.CurrentVersion) {
                    throw new ArgumentException(
                        $"升級步驟的目標版本 {toVersion} 大於目前版本 {source.CurrentVersion}。",
                        paramName
                    );
                }

                steps.Add(fromVersion, (toVersion, migrate));
            }

            return new VersioningPlan(source.CurrentVersion, path, source.MissingVersionAs, steps);
        }
    }
}
