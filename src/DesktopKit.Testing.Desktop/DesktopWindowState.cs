namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 受測 App 主視窗目前的顯示狀態。
/// </summary>
public enum DesktopWindowState {
    /// <summary>
    /// 視窗可見且不是最小化。被其他視窗蓋住時仍屬此狀態。
    /// </summary>
    Visible,

    /// <summary>
    /// 視窗最小化到工作列。
    /// </summary>
    Minimized,

    /// <summary>
    /// 視窗從未顯示，或已隱藏（例如縮到系統匣）。
    /// </summary>
    Hidden
}
