using System.Windows;
using System.Windows.Interop;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 包住 <see cref="Window" /> 的真實實作。
/// </summary>
internal sealed class WindowSurface : IWindowSurface {
    private readonly Window window;

    internal WindowSurface(Window window) {
        this.window = window;
    }

    public bool IsVisible => window.IsVisible;

    public bool IsMinimized => window.WindowState == WindowState.Minimized;

    public bool Topmost {
        get => window.Topmost;
        set => window.Topmost = value;
    }

    public void Show() {
        window.Show();
    }

    public void Normalize() {
        window.WindowState = WindowState.Normal;
    }

    public bool TryForeground() {
        return NativeMethods.SetForegroundWindow(GetHandle());
    }

    public bool Activate() {
        return window.Activate();
    }

    public void Flash() {
        _ = NativeMethods.FlashWindow(GetHandle(), true);
    }

    private nint GetHandle() {
        return new WindowInteropHelper(window).Handle;
    }
}
