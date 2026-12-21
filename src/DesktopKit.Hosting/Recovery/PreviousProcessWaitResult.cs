namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 新程序等待前一個程序結束的結果。
/// </summary>
internal enum PreviousProcessWaitResult {
    /// <summary>
    /// 找不到該程序、無法查詢，或已經結束，沒有等待。
    /// </summary>
    NotRunning,

    /// <summary>
    /// 等到該程序結束。
    /// </summary>
    Exited,

    /// <summary>
    /// 該識別碼已被較晚啟動的程序使用，不是前一個程序，沒有等待。
    /// </summary>
    Reused,

    /// <summary>
    /// 等待逾時，該程序仍在執行。
    /// </summary>
    TimedOut
}
