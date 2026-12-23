using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 以 Win32 查詢與還原受測處理序的視窗。除 <see cref="IsResponding" /> 有時限地等待視窗回應之外，
/// 其他呼叫都不等待視窗，UI 執行緒停住時仍會返回。
/// </summary>
internal static class NativeWindows {
    private const int ShowWindowRestore = 9;
    private const uint NullMessage = 0;
    private const uint AbortIfHung = 0x2;
    private const int MaxProbeMilliseconds = 1000;

    /// <summary>
    /// 取得視窗目前的狀態；視窗已不存在或不屬於該處理序時為 <see langword="null" />。
    /// </summary>
    internal static DesktopWindowState? GetState(nint windowHandle, int processId) {
        if (GetWindowThreadProcessId(windowHandle, out int owner) == 0 || owner != processId) {
            return null;
        }

        if (!IsWindowVisible(windowHandle)) {
            return DesktopWindowState.Hidden;
        }

        return IsIconic(windowHandle) ? DesktopWindowState.Minimized : DesktopWindowState.Visible;
    }

    /// <summary>
    /// 送出空訊息確認視窗有回應；單次等待不超過 <paramref name="limit" /> 與 1 秒，至少 1 毫秒。
    /// </summary>
    internal static bool IsResponding(nint windowHandle, TimeSpan limit) {
        uint milliseconds = (uint)Math.Clamp(limit.TotalMilliseconds, 1, MaxProbeMilliseconds);
        return SendMessageTimeout(windowHandle, NullMessage, 0, 0, AbortIfHung, milliseconds, out _) != 0;
    }

    /// <summary>
    /// 要求還原最小化的視窗，不等待視窗處理完成。
    /// </summary>
    internal static void Restore(nint windowHandle) {
        _ = ShowWindowAsync(windowHandle, ShowWindowRestore);
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint windowHandle, out int processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint windowHandle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint windowHandle);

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
    private static extern bool ShowWindowAsync(nint windowHandle, int command);
}
