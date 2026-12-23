using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using CloudyWing.DesktopKit.Testing.Desktop;
using Microsoft.Win32.SafeHandles;
using NUnit.Framework;
using Drawing = System.Drawing;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class WindowCaptureTests {
    private static readonly Color OwnColor = Color.FromRgb(0, 120, 200);
    private static readonly Color CoverColor = Color.FromRgb(210, 40, 40);
    private static readonly TimeSpan RenderTimeout = TimeSpan.FromSeconds(10);

    private readonly List<Window> windows = [];

    [TearDown]
    public void TearDown() {
        foreach (Window window in windows) {
            window.Close();
        }

        windows.Clear();
    }

    [Test]
    public void Capture_VisibleWindow_ReturnsOwnContentWithoutBorders() {
        Window window = ShowWindow(OwnColor, 200, 200, 320, 240);
        nint handle = new WindowInteropHelper(window).Handle;

        using Drawing.Bitmap result = CaptureUntilColor(handle, OwnColor);

        (int Width, int Height) expected = ReadContentSize(handle);
        // 系統外框線只在取得到外框寬度時裁掉，否則影像邊緣是外框線，取樣點內縮。
        int inset = HasBorderThickness(handle) ? 0 : 10;
        using (Assert.EnterMultipleScope()) {
            Assert.That((result.Width, result.Height), Is.EqualTo(expected));
            AssertColor(result.GetPixel(result.Width / 2, result.Height / 2), OwnColor);
            AssertColor(result.GetPixel(inset, result.Height / 2), OwnColor);
            AssertColor(result.GetPixel(result.Width - 1 - inset, result.Height / 2), OwnColor);
            AssertColor(result.GetPixel(result.Width / 2, result.Height - 1 - inset), OwnColor);
        }
    }

    [Test]
    public void Capture_WindowCoveredByAnotherWindow_ReturnsOwnContent() {
        Window window = ShowWindow(OwnColor, 200, 200, 320, 240);
        nint handle = new WindowInteropHelper(window).Handle;
        using (CaptureUntilColor(handle, OwnColor)) {
        }

        Window cover = ShowWindow(CoverColor, 150, 150, 440, 360, isTopmost: true);
        WaitUntil(() => IsSameColor(ReadScreenAtCenter(handle), CoverColor), "覆蓋視窗沒有蓋住受測視窗。");

        using Drawing.Bitmap result = WindowCapture.Capture(handle, Environment.ProcessId);

        using (Assert.EnterMultipleScope()) {
            AssertColor(ReadScreenAtCenter(handle), CoverColor);
            AssertColor(result.GetPixel(result.Width / 2, result.Height / 2), OwnColor);
            AssertColor(result.GetPixel(10, result.Height - 10), OwnColor);
        }

        Assert.That(cover.IsVisible, Is.True);
    }

    [Test]
    public void Capture_MinimizedWindow_ThrowsInvalidOperationException() {
        Window window = ShowWindow(OwnColor, 200, 200, 320, 240);
        nint handle = new WindowInteropHelper(window).Handle;
        window.WindowState = WindowState.Minimized;

        InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => WindowCapture.Capture(handle, Environment.ProcessId).Dispose());

        Assert.That(exception!.Message, Does.Contain("最小化"));
    }

    [Test]
    public void Capture_HiddenWindow_ThrowsInvalidOperationException() {
        Window window = ShowWindow(OwnColor, 200, 200, 320, 240);
        nint handle = new WindowInteropHelper(window).Handle;
        window.Hide();

        InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => WindowCapture.Capture(handle, Environment.ProcessId).Dispose());

        Assert.That(exception!.Message, Does.Contain("隱藏"));
    }

    [Test]
    public void Capture_ClosedWindow_ThrowsInvalidOperationException() {
        Window window = ShowWindow(OwnColor, 200, 200, 320, 240);
        nint handle = new WindowInteropHelper(window).Handle;
        window.Close();

        InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => WindowCapture.Capture(handle, Environment.ProcessId).Dispose());

        Assert.That(exception!.Message, Does.Contain("不存在"));
    }

    [Test]
    public void Capture_WindowOfAnotherProcess_ThrowsInvalidOperationException() {
        Window window = ShowWindow(OwnColor, 200, 200, 320, 240);
        nint handle = new WindowInteropHelper(window).Handle;

        InvalidOperationException? exception =
            Assert.Throws<InvalidOperationException>(() => WindowCapture.Capture(handle, Environment.ProcessId + 1).Dispose());

        Assert.That(exception!.Message, Does.Contain("不存在"));
    }

    [Test]
    public void Capture_WindowNotResponding_ThrowsInvalidOperationExceptionWithinTimeout() {
        using ManualResetEventSlim shown = new();
        using ManualResetEventSlim release = new();
        nint handle = 0;
        Dispatcher? dispatcher = null;
        Thread thread = new(() => {
            Window window = new() { Width = 320, Height = 240, ShowActivated = false, ShowInTaskbar = false };
            window.Show();
            handle = new WindowInteropHelper(window).Handle;
            dispatcher = window.Dispatcher;
            _ = dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => {
                shown.Set();
                // STA 執行緒的受控等待仍會處理傳入的訊息，改用原生等待才能讓視窗沒有回應。
                _ = WaitForSingleObject(release.WaitHandle.SafeWaitHandle, uint.MaxValue);
                window.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            });
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        try {
            Assert.That(shown.Wait(RenderTimeout), Is.True, "受測視窗沒有顯示。");

            Task<Exception?> capture = Task.Run(() => {
                try {
                    WindowCapture.Capture(handle, Environment.ProcessId, TimeSpan.FromMilliseconds(500)).Dispose();
                    return null;
                } catch (Exception exception) {
                    return exception;
                }
            });

            Assert.That(capture.Wait(RenderTimeout), Is.True, "擷取沒有在時限內返回。");
            using (Assert.EnterMultipleScope()) {
                Assert.That(capture.Result, Is.TypeOf<InvalidOperationException>());
                Assert.That(capture.Result?.Message, Does.Contain("沒有回應"));
            }
        } finally {
            release.Set();
            if (!thread.Join(RenderTimeout)) {
                dispatcher?.BeginInvokeShutdown(DispatcherPriority.Send);
            }
        }
    }

    [Test]
    public void Capture_WindowStopsRespondingAfterPreflight_ThrowsInvalidOperationExceptionWithinTimeout() {
        using ManualResetEventSlim shown = new();
        using ManualResetEventSlim release = new();
        bool isArmed = false;
        bool hasStalled = false;
        bool hasReplied = false;
        TimeSpan elapsed = TimeSpan.Zero;
        nint handle = 0;
        Dispatcher? dispatcher = null;
        Thread thread = new(() => {
            Window window = new() { Width = 320, Height = 240, ShowActivated = false, ShowInTaskbar = false };
            window.Show();
            handle = new WindowInteropHelper(window).Handle;
            dispatcher = window.Dispatcher;
            HwndSource.FromHwnd(handle).AddHook((nint _, int message, nint _, nint _, ref bool isHandled) => {
                if (message == 0 && InSendMessage() && Volatile.Read(ref isArmed)) {
                    Volatile.Write(ref isArmed, false);
                    Volatile.Write(ref hasStalled, true);
                    isHandled = true;
                    // 先放行送出端，讓回應檢查通過，之後才停住，使停住發生在擷取畫面的階段。
                    Volatile.Write(ref hasReplied, ReplyMessage(0));
                    _ = WaitForSingleObject(release.WaitHandle.SafeWaitHandle, uint.MaxValue);
                }

                return 0;
            });
            _ = dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, shown.Set);
            Dispatcher.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        try {
            Assert.That(shown.Wait(RenderTimeout), Is.True, "受測視窗沒有顯示。");
            Volatile.Write(ref isArmed, true);

            Task<Exception?> capture = Task.Run(() => {
                long start = Stopwatch.GetTimestamp();
                try {
                    WindowCapture.Capture(handle, Environment.ProcessId, TimeSpan.FromMilliseconds(500)).Dispose();
                    return null;
                } catch (Exception exception) {
                    return exception;
                } finally {
                    elapsed = Stopwatch.GetElapsedTime(start);
                }
            });

            Assert.That(capture.Wait(RenderTimeout), Is.True, "擷取沒有在時限內返回。");
            using (Assert.EnterMultipleScope()) {
                Assert.That(Volatile.Read(ref hasStalled), Is.True, "視窗沒有在回應檢查之後停住。");
                Assert.That(Volatile.Read(ref hasReplied), Is.True, "送出端沒有在視窗停住前放行。");
                Assert.That(capture.Result, Is.TypeOf<InvalidOperationException>());
                Assert.That(capture.Result?.Message, Does.Contain("沒有回應"));
                // 上限低於預設的 5 秒，擷取沒有沿用指定的時限時會失敗。
                Assert.That(elapsed, Is.LessThan(TimeSpan.FromSeconds(4)));
            }
        } finally {
            release.Set();
            dispatcher?.BeginInvokeShutdown(DispatcherPriority.Background);
            _ = thread.Join(RenderTimeout);
        }
    }

    private Window ShowWindow(Color color, double left, double top, double width, double height, bool isTopmost = false) {
        Window window = new() {
            Background = new SolidColorBrush(color),
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = left,
            Top = top,
            Width = width,
            Height = height,
            Topmost = isTopmost,
            ShowActivated = false,
            ShowInTaskbar = false
        };
        windows.Add(window);
        window.Show();
        return window;
    }

    // 視窗內容由繪圖執行緒非同步呈現，顯示後需要一段時間才能取得。
    private static Drawing.Bitmap CaptureUntilColor(nint handle, Color color) {
        Drawing.Bitmap? result = null;
        WaitUntil(
            () => {
                result?.Dispose();
                result = WindowCapture.Capture(handle, Environment.ProcessId);
                return IsSameColor(result.GetPixel(result.Width / 2, result.Height / 2), color);
            },
            "受測視窗沒有呈現預期的顏色。"
        );
        return result!;
    }

    private static void WaitUntil(Func<bool> condition, string message) {
        long start = Stopwatch.GetTimestamp();
        while (!condition()) {
            if (Stopwatch.GetElapsedTime(start) > RenderTimeout) {
                Assert.Fail(message);
            }

            DispatcherFrame frame = new();
            _ = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => frame.Continue = false);
            Dispatcher.PushFrame(frame);
            Thread.Sleep(20);
        }
    }

    private static Drawing.Color ReadScreenAtCenter(nint handle) {
        nint previous = SetThreadDpiAwarenessContext(-4);
        try {
            GetWindowRect(handle, out NativeRect rect);
            using Drawing.Bitmap pixel = new(1, 1);
            using (Drawing.Graphics graphics = Drawing.Graphics.FromImage(pixel)) {
                graphics.CopyFromScreen((rect.Left + rect.Right) / 2, (rect.Top + rect.Bottom) / 2, 0, 0, new Drawing.Size(1, 1));
            }

            return pixel.GetPixel(0, 0);
        } finally {
            SetThreadDpiAwarenessContext(previous);
        }
    }

    private static bool HasBorderThickness(nint handle) {
        return DwmGetWindowAttribute(handle, 37, out int _, sizeof(int)) == 0;
    }

    // 寬度為用戶區，高度為可見外框上緣（含標題列）到用戶區下緣；取不到外框寬度時為整個可見外框。
    private static (int Width, int Height) ReadContentSize(nint handle) {
        nint previous = SetThreadDpiAwarenessContext(-4);
        try {
            Assert.That(DwmGetWindowAttribute(handle, 9, out NativeRect frame, Marshal.SizeOf<NativeRect>()), Is.Zero);
            if (!HasBorderThickness(handle)) {
                return (frame.Right - frame.Left, frame.Bottom - frame.Top);
            }

            GetClientRect(handle, out NativeRect client);
            NativePoint origin = default;
            ClientToScreen(handle, ref origin);
            return (client.Right, origin.Y + client.Bottom - frame.Top);
        } finally {
            SetThreadDpiAwarenessContext(previous);
        }
    }

    // 色彩管理可能使像素值有些微差異。
    private static bool IsSameColor(Drawing.Color actual, Color expected) {
        const int tolerance = 8;
        return Math.Abs(actual.R - expected.R) <= tolerance
            && Math.Abs(actual.G - expected.G) <= tolerance
            && Math.Abs(actual.B - expected.B) <= tolerance;
    }

    private static void AssertColor(Drawing.Color actual, Color expected) {
        Assert.That(IsSameColor(actual, expected), Is.True, $"實際顏色 {actual}，預期 {expected}。");
    }

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool InSendMessage();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReplyMessage(nint result);

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint dpiContext);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint windowHandle, out NativeRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint windowHandle, out NativeRect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(nint windowHandle, ref NativePoint point);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint windowHandle, int attribute, out NativeRect value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint windowHandle, int attribute, out int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
