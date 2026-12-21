namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 設定檔讀取並解析後的狀態。
/// </summary>
public enum ConfigReadStatus {
    /// <summary>
    /// 檔案存在且已成功解析。
    /// </summary>
    Loaded,

    /// <summary>
    /// 檔案不存在。
    /// </summary>
    NotFound,

    /// <summary>
    /// 檔案存在但內容無法解析。
    /// </summary>
    Corrupt
}

/// <summary>
/// 設定檔讀取並解析後的結果，可區分檔案不存在與檔案損毀。
/// </summary>
/// <typeparam name="T">解析後的設定型別。</typeparam>
public sealed record ConfigReadResult<T> {
    /// <summary>
    /// 取得讀取狀態。
    /// </summary>
    public required ConfigReadStatus Status { get; init; }

    /// <summary>
    /// 取得解析後的設定。
    /// </summary>
    /// <value>狀態不是 <see cref="ConfigReadStatus.Loaded" /> 時為預設值。</value>
    public T? Value { get; init; }

    /// <summary>
    /// 取得檔案內容的 SHA-256 雜湊（大寫十六進位）。
    /// </summary>
    /// <value>檔案不存在時為 <see langword="null" />。</value>
    public string? Sha256 { get; init; }

    /// <summary>
    /// 取得解析失敗時的例外。
    /// </summary>
    /// <value>其他狀態為 <see langword="null" />。</value>
    public Exception? Error { get; init; }
}
