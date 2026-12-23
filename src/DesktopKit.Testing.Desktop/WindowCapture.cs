using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 以 <c>PrintWindow</c> 向視窗取得它自己的畫面。不讀取螢幕，因此蓋在上面的其他視窗不會進入影像。
/// </summary>
internal static class WindowCapture {
    // PW_RENDERFULLCONTENT：包含 DirectComposition 繪製的內容，WebView2 需要它。
    private const uint RenderFullContent = 0x2;
    private const int ExtendedFrameBoundsAttribute = 9;
    private const int VisibleFrameBorderThicknessAttribute = 37;
    private const uint NullMessage = 0x0;
    private const uint SendBlock = 0x1;
    private const uint SendAbortIfHung = 0x2;
    private static readonly nint PerMonitorAwareV2 = -4;
    private static readonly TimeSpan DefaultResponseTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// 擷取視窗可見的外框範圍。
    /// </summary>
    /// <param name="windowHandle">要擷取的視窗控制代碼。</param>
    /// <param name="processId">視窗應屬於的處理序識別碼；控制代碼值被系統重用給其他處理序的視窗時不擷取。</param>
    /// <param name="responseTimeout">等待視窗回應的時限；<see langword="null" /> 時為 5 秒。</param>
    /// <exception cref="InvalidOperationException">視窗不存在、已隱藏、已最小化、沒有回應，或系統無法取得視窗內容。</exception>
    internal static Bitmap Capture(nint windowHandle, int processId, TimeSpan? responseTimeout = null) {
        // 呼叫端的處理序不一定宣告 DPI 感知；未宣告時視窗座標會被縮放，與實際像素不一致。
        nint previous = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        try {
            return CapturePhysical(windowHandle, processId, responseTimeout ?? DefaultResponseTimeout);
        } finally {
            if (previous != 0) {
                SetThreadDpiAwarenessContext(previous);
            }
        }
    }

    private static Bitmap CapturePhysical(nint windowHandle, int processId, TimeSpan responseTimeout) {
        if (GetWindowThreadProcessId(windowHandle, out int owner) == 0 || owner != processId) {
            throw new InvalidOperationException("視窗已不存在，無法擷取。");
        }

        if (!IsWindowVisible(windowHandle)) {
            throw new InvalidOperationException("視窗已隱藏（例如縮到系統匣），無法擷取。");
        }

        if (IsIconic(windowHandle)) {
            throw new InvalidOperationException("視窗已最小化，無法擷取。");
        }

        if (!GetWindowRect(windowHandle, out NativeRect window)) {
            throw CreateNativeFailure("無法取得視窗的位置與大小。");
        }

        int width = window.Right - window.Left;
        int height = window.Bottom - window.Top;
        if (width <= 0 || height <= 0) {
            throw new InvalidOperationException("視窗沒有可擷取的範圍。");
        }

        // 回應檢查與擷取畫面共用同一個時限。
        long start = Stopwatch.GetTimestamp();
        EnsureResponding(windowHandle, responseTimeout);
        TimeSpan remaining = responseTimeout - Stopwatch.GetElapsedTime(start);

        using Bitmap full = PrintWithinTimeout(windowHandle, width, height, remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
        return full.Clone(GetVisibleArea(windowHandle, window), full.PixelFormat);
    }

    // 已經停住的視窗在這裡就能判定，不必啟動擷取用的執行緒，也不會留下等不到返回的執行緒。
    // 視窗屬於呼叫端的執行緒時，訊息直接交給視窗程序，不會等待。
    private static void EnsureResponding(nint windowHandle, TimeSpan timeout) {
        uint milliseconds = (uint)timeout.TotalMilliseconds;
        if (SendMessageTimeout(windowHandle, NullMessage, 0, 0, SendBlock | SendAbortIfHung, milliseconds, out _) == 0) {
            throw CreateNotRespondingFailure();
        }
    }

    // PrintWindow 要求視窗所屬執行緒繪製且沒有時限，視窗可能在回應檢查之後才停住，因此在專用執行緒呼叫並限時等待。
    // 停住的呼叫無法中止，逾時後放棄該執行緒，影像由它在 PrintWindow 返回後自行釋放。
    // 不使用 ThreadPool，避免停住的呼叫占用集區的執行緒。
    private static Bitmap PrintWithinTimeout(nint windowHandle, int width, int height, TimeSpan timeout) {
        // 擷取結果與「呼叫端已放棄」以同一個欄位交接，先寫入的一方決定影像由誰釋放。
        object? outcome = null;
        object abandoned = new();
        Thread thread = new(() => {
            object result;
            try {
                result = Print(windowHandle, width, height);
            } catch (Exception exception) {
                // 這個執行緒未處理的例外會使整個處理序結束，因此全部交回呼叫端。
                result = ExceptionDispatchInfo.Capture(exception);
            }

            if (Interlocked.CompareExchange(ref outcome, result, null) is not null) {
                (result as Bitmap)?.Dispose();
            }
        }) {
            IsBackground = true,
            Name = "DesktopKit.WindowCapture"
        };
        thread.Start();
        _ = thread.Join(timeout);

        switch (Interlocked.CompareExchange(ref outcome, abandoned, null)) {
            case Bitmap image:
                return image;
            case ExceptionDispatchInfo failure:
                failure.Throw();
                throw new UnreachableException();
            default:
                throw CreateNotRespondingFailure();
        }
    }

    private static Bitmap Print(nint windowHandle, int width, int height) {
        // DPI 感知設定是逐執行緒的，不會沿用呼叫端的設定。
        _ = SetThreadDpiAwarenessContext(PerMonitorAwareV2);
        Bitmap image = new(width, height, PixelFormat.Format24bppRgb);
        try {
            using Graphics graphics = Graphics.FromImage(image);
            nint deviceContext = graphics.GetHdc();
            try {
                if (!PrintWindow(windowHandle, deviceContext, RenderFullContent)) {
                    throw CreateNativeFailure("系統無法取得視窗內容。");
                }
            } finally {
                graphics.ReleaseHdc(deviceContext);
            }

            return image;
        } catch {
            image.Dispose();
            throw;
        }
    }

    // 視窗範圍包含看不見的調整大小邊框，以 DWM 回報的可見外框裁掉；取不到時保留整個視窗範圍。
    private static Rectangle GetVisibleArea(nint windowHandle, NativeRect window) {
        Rectangle whole = new(0, 0, window.Right - window.Left, window.Bottom - window.Top);
        if (DwmGetWindowAttribute(windowHandle, ExtendedFrameBoundsAttribute, out NativeRect frame, Marshal.SizeOf<NativeRect>()) != 0) {
            return whole;
        }

        frame = ExcludeSystemBorder(windowHandle, frame);
        Rectangle visible = Rectangle.Intersect(
            whole,
            Rectangle.FromLTRB(frame.Left - window.Left, frame.Top - window.Top, frame.Right - window.Left, frame.Bottom - window.Top)
        );
        return visible.Width > 0 && visible.Height > 0 ? visible : whole;
    }

    // 可見外框含系統另外疊上的外框線，PrintWindow 不會繪製它，留在影像中是一條黑線。
    // 左、右、下三邊只裁掉用戶區以外的部分，自繪標題列等用戶區延伸到邊緣的視窗因此不會少掉內容；上緣由標題列繪製，不裁。
    // 取不到外框寬度（Windows 11 之前）或用戶區時不裁。
    private static NativeRect ExcludeSystemBorder(nint windowHandle, NativeRect frame) {
        NativePoint origin = default;
        if (DwmGetWindowAttribute(windowHandle, VisibleFrameBorderThicknessAttribute, out int thickness, sizeof(int)) != 0
            || !GetClientRect(windowHandle, out NativeRect client)
            || !ClientToScreen(windowHandle, ref origin)
        ) {
            return frame;
        }

        frame.Left += Math.Clamp(origin.X - frame.Left, 0, thickness);
        frame.Right -= Math.Clamp(frame.Right - (origin.X + client.Right), 0, thickness);
        frame.Bottom -= Math.Clamp(frame.Bottom - (origin.Y + client.Bottom), 0, thickness);
        return frame;
    }

    private static InvalidOperationException CreateNotRespondingFailure() {
        return new InvalidOperationException("視窗沒有回應（UI 執行緒可能正在忙碌或停住），無法擷取。");
    }

    private static InvalidOperationException CreateNativeFailure(string message) {
        int error = Marshal.GetLastPInvokeError();
        return error == 0
            ? new InvalidOperationException(message)
            : new InvalidOperationException(message, new Win32Exception(error));
    }

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint dpiContext);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint windowHandle, out int processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint windowHandle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint windowHandle);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint windowHandle, out NativeRect rect);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(nint windowHandle, nint deviceContext, uint flags);

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    private static extern nint SendMessageTimeout(
        nint windowHandle,
        uint message,
        nint wParam,
        nint lParam,
        uint flags,
        uint timeoutMilliseconds,
        out nint result
    );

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
