namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 按下視窗關閉鈕時的行為。
/// </summary>
public enum CloseBehavior {
    /// <summary>
    /// 結束程式。
    /// </summary>
    Exit,

    /// <summary>
    /// 隱藏視窗並縮到系統匣，程式繼續執行。
    /// </summary>
    MinimizeToTray
}
