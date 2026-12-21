using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 啟動時顯示視窗的接縫，流程不直接依賴 WPF 視窗。
/// </summary>
internal interface IStartupWindowSurface {
    void Show();

    void ShowMinimized();
}

/// <summary>
/// 啟動時最小化的流程：隱藏只在系統匣圖示確定顯示成功時才發生，否則一律以最小化顯示，不會留下沒有任何入口的狀態。
/// </summary>
internal sealed partial class StartMinimizedFlow {
    private readonly IStartupWindowSurface surface;
    private readonly Func<bool>? tryShowTray;
    private readonly ILogger logger;

    internal StartMinimizedFlow(IStartupWindowSurface surface, Func<bool>? tryShowTray, ILogger logger) {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(logger);

        this.surface = surface;
        this.tryShowTray = tryShowTray;
        this.logger = logger;
    }

    internal StartupPresentation Present(bool startMinimized) {
        if (!startMinimized) {
            surface.Show();
            return StartupPresentation.Shown;
        }

        if (tryShowTray is null) {
            surface.ShowMinimized();
            return StartupPresentation.Minimized;
        }

        if (tryShowTray()) {
            LogHiddenToTray();
            return StartupPresentation.HiddenToTray;
        }

        LogTrayUnavailable();
        surface.ShowMinimized();
        return StartupPresentation.Minimized;
    }

    [LoggerMessage(EventId = 4851, Level = LogLevel.Information, Message = "已隱藏到系統匣啟動。")]
    private partial void LogHiddenToTray();

    [LoggerMessage(EventId = 4852, Level = LogLevel.Warning, Message = "系統匣圖示無法顯示，改為最小化啟動。")]
    private partial void LogTrayUnavailable();
}
