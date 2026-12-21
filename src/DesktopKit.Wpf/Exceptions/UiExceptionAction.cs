namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// UI 執行緒未處理例外的處置方式。
/// </summary>
public enum UiExceptionAction {
    /// <summary>
    /// 記錄例外，顯示錯誤提示後結束程式。這是預設處置。
    /// </summary>
    ShowErrorAndExit,

    /// <summary>
    /// 記錄例外後忽略，程式繼續執行。例外發生後的程式狀態可能已經損毀，使用前須確認可以安全繼續。
    /// </summary>
    Ignore,

    /// <summary>
    /// 記錄例外後不標記為已處理，交給 WPF 的預設行為，程式會終止。
    /// </summary>
    LeaveUnhandled
}
