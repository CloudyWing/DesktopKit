namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="StartMinimized.IsRequested" /> 的選項。
/// </summary>
public sealed class StartMinimizedOptions {
    /// <summary>
    /// 取得或設定表示「啟動時最小化」的命令列參數，區分大小寫，預設為 <c>--start-minimized</c>。
    /// </summary>
    public string Argument { get; set; } = "--start-minimized";

    /// <summary>
    /// 取得或設定一個值，用以指出 MSIX 版由 StartupTask 開機啟動時是否最小化。
    /// </summary>
    /// <value>預設為 <see langword="false" />。</value>
    /// <remarks>
    /// StartupTask 不能帶命令列參數，因此 <see cref="Argument" /> 對開機啟動無效，由 App 保存偏好後設定此選項。
    /// </remarks>
    public bool StartMinimizedOnStartupTask { get; set; }
}

/// <summary>
/// <see cref="StartMinimized.Present" /> 實際採用的顯示方式。
/// </summary>
public enum StartupPresentation {
    /// <summary>
    /// 一般顯示視窗。
    /// </summary>
    Shown,

    /// <summary>
    /// 視窗保持隱藏，系統匣圖示已顯示。
    /// </summary>
    HiddenToTray,

    /// <summary>
    /// 視窗以最小化顯示在工作列。
    /// </summary>
    Minimized
}
