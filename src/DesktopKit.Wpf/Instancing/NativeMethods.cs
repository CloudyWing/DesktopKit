using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 視窗前景相關的 Win32 呼叫。
/// </summary>
internal static partial class NativeMethods {
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetForegroundWindow(nint windowHandle);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AllowSetForegroundWindow(int processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint serverProcessId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool FlashWindow(nint windowHandle, [MarshalAs(UnmanagedType.Bool)] bool invert);
}
