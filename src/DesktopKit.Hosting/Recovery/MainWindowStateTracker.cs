using System.Windows;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 追蹤主視窗是否隱藏、最小化或已關閉，使換手流程在背景執行緒讀取狀態，不存取視窗。
/// </summary>
internal sealed class MainWindowStateTracker : IDisposable {
    private readonly Window window;
    private volatile bool isHiddenOrMinimized;
    private volatile bool isClosed;

    /// <summary>
    /// 初始化追蹤器，必須在視窗所屬的 UI 執行緒建立。
    /// </summary>
    /// <param name="window">主視窗。</param>
    /// <exception cref="ArgumentNullException"><paramref name="window" /> 為 <see langword="null" />。</exception>
    internal MainWindowStateTracker(Window window) {
        ArgumentNullException.ThrowIfNull(window);

        this.window = window;
        isHiddenOrMinimized = ReadHiddenOrMinimized();
        window.IsVisibleChanged += OnVisibleChanged;
        window.StateChanged += OnStateChanged;
        window.Closed += OnClosed;
    }

    /// <summary>
    /// 取得主視窗最後已知狀態是否為隱藏或最小化。
    /// </summary>
    internal bool IsHiddenOrMinimized => isHiddenOrMinimized;

    /// <summary>
    /// 取得主視窗是否已關閉。
    /// </summary>
    internal bool IsClosed => isClosed;

    /// <summary>
    /// 取消訂閱視窗事件。
    /// </summary>
    public void Dispose() {
        window.IsVisibleChanged -= OnVisibleChanged;
        window.StateChanged -= OnStateChanged;
        window.Closed -= OnClosed;
    }

    private bool ReadHiddenOrMinimized() {
        return !window.IsVisible || window.WindowState == WindowState.Minimized;
    }

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) {
        isHiddenOrMinimized = ReadHiddenOrMinimized();
    }

    private void OnStateChanged(object? sender, EventArgs e) {
        isHiddenOrMinimized = ReadHiddenOrMinimized();
    }

    private void OnClosed(object? sender, EventArgs e) {
        isClosed = true;
    }
}
