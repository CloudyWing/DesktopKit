namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 單一執行個體協商的結果。
/// </summary>
public enum SingleInstanceOutcome {
    /// <summary>
    /// 目前的程序是主要執行個體，應繼續啟動。
    /// </summary>
    Primary,

    /// <summary>
    /// 已通知既有的執行個體，目前的程序應立即結束。
    /// </summary>
    SignaledPrimary,

    /// <summary>
    /// 既有的執行個體沒有在時間內回應，目前的程序應提示後結束。
    /// </summary>
    TimedOut
}
