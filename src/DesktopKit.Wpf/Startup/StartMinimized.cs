using System.Windows;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 判定是否要「啟動時最小化」，並依結果顯示視窗。
/// </summary>
public static class StartMinimized {
    /// <summary>
    /// 判定命令列參數中是否含有表示「啟動時最小化」的參數。
    /// </summary>
    /// <remarks>
    /// 只認一個參數名稱（預設 <c>--start-minimized</c>），以序數比較（區分大小寫），名稱可由 <see cref="StartMinimizedOptions.Argument" /> 覆寫。
    /// 第二個執行個體帶同一個參數時，參數會經 <c>ActivationRequested</c> 傳給主要執行個體；App 的處理常式應以本方法判定，
    /// 為 <see langword="true" /> 時不呼叫 <c>WindowActivation.Restore</c>，套件不自動處理。
    /// </remarks>
    /// <param name="arguments">命令列參數。</param>
    /// <param name="options">選項；未傳入時使用預設值。</param>
    /// <returns>含有該參數時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="arguments" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><see cref="StartMinimizedOptions.Argument" /> 為空白。</exception>
    public static bool IsRequested(IReadOnlyList<string> arguments, StartMinimizedOptions? options = null) {
        ArgumentNullException.ThrowIfNull(arguments);

        string argument = (options ?? new StartMinimizedOptions()).Argument;
        ArgumentException.ThrowIfNullOrWhiteSpace(argument, nameof(options));

        return arguments.Any(item => string.Equals(item, argument, StringComparison.Ordinal));
    }

    /// <summary>
    /// 依 <paramref name="startMinimized" /> 顯示視窗，取代 App 原本的 <c>window.Show()</c>。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 必須在視窗所屬的 UI 執行緒、第一次顯示之前呼叫，建議在啟動委派內、主視窗建立之後呼叫，
    /// 使 <c>Show()</c> 擲出的例外由啟動防護處理。
    /// </para>
    /// <para>
    /// <paramref name="startMinimized" /> 為 <see langword="true" /> 時：<see cref="StartMinimizedPresentOptions.Tray" /> 非 <see langword="null" /> 且圖示顯示成功，
    /// 視窗保持隱藏（圖示由本方法顯示，不受 App 自己的圖示可見性規則約束，否則視窗不可達）；否則以最小化顯示在工作列，
    /// 且不啟用視窗（<c>ShowActivated</c> 為 <see langword="false" />），避免開機自動啟動時搶走使用者的前景。
    /// 本方法不擲出系統匣失敗，改為最小化顯示。
    /// </para>
    /// </remarks>
    /// <param name="window">要顯示的視窗。</param>
    /// <param name="startMinimized">是否啟動時最小化。</param>
    /// <param name="options">系統匣圖示與記錄器；未傳入時直接最小化顯示且不記錄。</param>
    /// <returns>實際採用的顯示方式。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="window" /> 為 <see langword="null" />。</exception>
    public static StartupPresentation Present(
        Window window,
        bool startMinimized,
        StartMinimizedPresentOptions? options = null
    ) {
        ArgumentNullException.ThrowIfNull(window);

        TrayIconService? tray = options?.Tray;
        StartMinimizedFlow flow = new(
            new WindowStartupSurface(window),
            tray is null ? null : tray.TryShow,
            options?.Logger ?? NullLogger.Instance
        );
        return flow.Present(startMinimized);
    }

    private sealed class WindowStartupSurface : IStartupWindowSurface {
        private readonly Window window;

        internal WindowStartupSurface(Window window) {
            this.window = window;
        }

        public void Show() {
            window.Show();
        }

        public void ShowMinimized() {
            window.ShowActivated = false;
            window.WindowState = WindowState.Minimized;
            window.Show();
        }
    }
}
