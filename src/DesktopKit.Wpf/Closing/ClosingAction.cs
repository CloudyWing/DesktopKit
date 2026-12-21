namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 關閉狀態機對一次 <c>Window.Closing</c> 的處置。
/// </summary>
internal enum ClosingAction {
    /// <summary>
    /// 不取消，視窗照常關閉。
    /// </summary>
    AllowClose,

    /// <summary>
    /// 取消這次關閉。視窗已隱藏到系統匣，或已啟動關閉前的非同步作業。
    /// </summary>
    Cancel,

    /// <summary>
    /// 取消這次關閉並忽略，關閉作業進行中收到的重複要求。
    /// </summary>
    CancelAndIgnore,

    /// <summary>
    /// 取消這次關閉，視窗保持開啟並已通知使用者。
    /// </summary>
    CancelAndKeepOpen
}
