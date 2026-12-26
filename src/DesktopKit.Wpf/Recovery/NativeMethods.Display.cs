using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Wpf;

internal static partial class NativeMethods {
    [return: MarshalAs(UnmanagedType.Bool)]
    internal delegate bool MonitorEnumProc(nint monitor, nint deviceContext, nint clipRect, nint data);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool EnumDisplayMonitors(nint deviceContext, nint clipRect, MonitorEnumProc callback, nint data);
}
