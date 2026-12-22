using System.Windows;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 包住 <see cref="Window" /> 的真實實作，負責把操作切到視窗所屬的 UI 執行緒。
/// </summary>
internal sealed class WindowCloseSurface : ICloseSurface {
    private readonly Window window;

    internal WindowCloseSurface(Window window) {
        this.window = window;
    }

    public void Hide() {
        if (window.Dispatcher.CheckAccess()) {
            window.Hide();
            return;
        }

        window.Dispatcher.Invoke(window.Hide);
    }

    public void Show() {
        if (window.Dispatcher.CheckAccess()) {
            window.Show();
            return;
        }

        _ = window.Dispatcher.BeginInvoke(window.Show);
    }

    public void RequestClose() {
        // 延後到目前的 Closing 處理結束之後再關閉一次，下一次 Closing 會被放行。
        _ = window.Dispatcher.BeginInvoke(window.Close);
    }

    public void Post(Action action) {
        _ = window.Dispatcher.BeginInvoke(action);
    }

    public void ShowNotice(string message, string? title) {
        // 以 BeginInvoke 顯示，不阻塞呼叫端：呼叫端可能正在 Closing 事件內，或在非 UI 執行緒。
        _ = window.Dispatcher.BeginInvoke(
            () => MessageBox.Show(window, message, title ?? "", MessageBoxButton.OK, MessageBoxImage.Warning)
        );
    }
}
