namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// <see cref="JsonSettingsStore{T}.LoadAsync(CancellationToken)" /> 的結果類別。
/// </summary>
public enum JsonSettingsLoadStatus {
    /// <summary>
    /// 檔案存在且已成功解析。
    /// </summary>
    Loaded = 0,

    /// <summary>
    /// 檔案不存在。回傳預設值，不建立檔案。
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// 檔案存在但內容無法使用，原檔不動。
    /// </summary>
    Corrupt = 2,

    /// <summary>
    /// 範本建立或遷移寫回在重試上限內持續衝突。
    /// </summary>
    Conflict = 3,

    /// <summary>
    /// 檔案版本較舊，已依序升級並寫回。
    /// </summary>
    Migrated = 4,

    /// <summary>
    /// 檔案不存在，已由出廠範本建立。
    /// </summary>
    CreatedFromTemplate = 5,

    /// <summary>
    /// 升級失敗（步驟擲出例外、缺少步驟，或升級後的內容無法使用），原檔不動。
    /// </summary>
    MigrationFailed = 6,

    /// <summary>
    /// 檔案版本高於目前程式認得的版本，原檔不動，不降版。
    /// </summary>
    UnsupportedVersion = 7
}

/// <summary>
/// 設定檔載入結果。
/// </summary>
/// <typeparam name="T">設定型別。</typeparam>
public sealed record JsonSettingsLoadResult<T> where T : class {
    /// <summary>
    /// 取得結果類別。
    /// </summary>
    public required JsonSettingsLoadStatus Status { get; init; }

    /// <summary>
    /// 取得載入的設定。
    /// </summary>
    /// <value>
    /// <see cref="JsonSettingsLoadStatus.NotFound" /> 時為預設值的新執行個體；
    /// <see cref="JsonSettingsLoadStatus.Corrupt" />、<see cref="JsonSettingsLoadStatus.Conflict" />、
    /// <see cref="JsonSettingsLoadStatus.MigrationFailed" /> 與 <see cref="JsonSettingsLoadStatus.UnsupportedVersion" /> 時為 <see langword="null" />，
    /// 避免呼叫端把預設值誤認為檔案內容。
    /// </value>
    public T? Value { get; init; }

    /// <summary>
    /// 取得檔案目前內容的 SHA-256 雜湊（大寫十六進位），可直接作為
    /// <see cref="JsonSettingsStore{T}.SaveAsync(T, string?, CancellationToken)" /> 的 <c>expectedSha256</c>。
    /// </summary>
    /// <value>檔案不存在時為 <see langword="null" />。</value>
    public string? Sha256 { get; init; }

    /// <summary>
    /// 取得無法使用的原因。
    /// </summary>
    /// <value>
    /// <see cref="JsonSettingsLoadStatus.Corrupt" />、<see cref="JsonSettingsLoadStatus.MigrationFailed" /> 與
    /// <see cref="JsonSettingsLoadStatus.UnsupportedVersion" /> 時為原因；其他狀態為 <see langword="null" />。
    /// </value>
    public Exception? Error { get; init; }

    /// <summary>
    /// 取得載入當時檔案內的版本（遷移時為遷移前的版本，由範本建立時為範本的版本）。
    /// </summary>
    /// <value>未啟用版本設定、檔案不存在或版本無法判讀時為 <see langword="null" />。</value>
    public int? FileVersion { get; init; }
}
