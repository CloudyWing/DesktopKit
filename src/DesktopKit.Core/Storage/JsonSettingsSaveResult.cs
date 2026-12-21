namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 設定存檔或更新的結果類別。
/// </summary>
public enum JsonSettingsSaveStatus {
    /// <summary>
    /// 已寫入。
    /// </summary>
    Saved = 0,

    /// <summary>
    /// 更新委派回傳 <see langword="null" />，不需要變更，未寫入。
    /// </summary>
    Unchanged = 1,

    /// <summary>
    /// 檔案內容與預期不符，未寫入。
    /// </summary>
    Conflict = 2,

    /// <summary>
    /// 驗證函式判定內容無效，未寫入。
    /// </summary>
    ValidationFailed = 3,

    /// <summary>
    /// 目前的檔案無法讀取（損毀、遷移失敗或版本高於已知），未呼叫更新委派，未寫入。
    /// </summary>
    Unreadable = 4
}

/// <summary>
/// 設定存檔或更新的結果。
/// </summary>
/// <typeparam name="T">設定型別。</typeparam>
public sealed record JsonSettingsSaveResult<T> where T : class {
    /// <summary>
    /// 取得結果類別。
    /// </summary>
    public required JsonSettingsSaveStatus Status { get; init; }

    /// <summary>
    /// 取得存檔或更新所涉及的設定值。
    /// </summary>
    /// <value>
    /// <see cref="JsonSettingsSaveStatus.Saved" /> 時為存入的值；<see cref="JsonSettingsSaveStatus.Unchanged" /> 時為目前的值；
    /// <see cref="JsonSettingsSaveStatus.ValidationFailed" /> 時為被拒絕的值；其他狀態為 <see langword="null" />。
    /// </value>
    public T? Value { get; init; }

    /// <summary>
    /// 取得檔案內容的 SHA-256 雜湊。
    /// </summary>
    /// <value>
    /// <see cref="JsonSettingsSaveStatus.Saved" /> 時為新檔案的雜湊；<see cref="JsonSettingsSaveStatus.Conflict" /> 時為目前檔案的雜湊
    /// （檔案不存在時為 <see langword="null" />）；<see cref="JsonSettingsSaveStatus.Unchanged" /> 與
    /// <see cref="JsonSettingsSaveStatus.Unreadable" /> 時為載入當時檔案的雜湊。
    /// </value>
    public string? Sha256 { get; init; }

    /// <summary>
    /// 取得無法讀取的原因。
    /// </summary>
    /// <value><see cref="JsonSettingsSaveStatus.Unreadable" /> 時為無法讀取的原因；其他狀態為 <see langword="null" />。</value>
    public Exception? Error { get; init; }

    /// <summary>
    /// 取得實際嘗試的次數（單次存檔為 1）。
    /// </summary>
    public required int Attempts { get; init; }
}
