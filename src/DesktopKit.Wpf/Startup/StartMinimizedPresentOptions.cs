using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="StartMinimized.Present" /> 的選項。
/// </summary>
public sealed class StartMinimizedPresentOptions {
    /// <summary>
    /// 取得或設定系統匣圖示；<see langword="null" /> 時直接最小化顯示，預設為 <see langword="null" />。
    /// </summary>
    public TrayIconService? Tray { get; set; }

    /// <summary>
    /// 取得或設定記錄器；<see langword="null" /> 時不記錄，預設為 <see langword="null" />。
    /// </summary>
    public ILogger? Logger { get; set; }
}
