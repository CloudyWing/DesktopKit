namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 還原隱藏或最小化的視窗並置前的流程。
/// </summary>
internal static class WindowRestoreFlow {
    internal static void Restore(IWindowSurface window) {
        ArgumentNullException.ThrowIfNull(window);

        if (!window.IsVisible) {
            window.Show();
        }

        if (window.IsMinimized) {
            window.Normalize();
        }

        if (window.TryForeground()) {
            return;
        }

        // 沒有前景權限時，切換 Topmost 讓視窗浮到最上層，再嘗試啟用；仍失敗就閃爍工作列按鈕提示使用者。
        bool originalTopmost = window.Topmost;
        window.Topmost = true;
        window.Topmost = originalTopmost;
        if (!window.Activate()) {
            window.Flash();
        }
    }
}
