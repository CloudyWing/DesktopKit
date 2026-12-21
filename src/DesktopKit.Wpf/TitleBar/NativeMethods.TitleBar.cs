using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 標題列相關的 DWM 呼叫。
/// </summary>
internal static partial class NativeMethods {
    /// <summary>
    /// 設定視窗的 DWM 屬性。
    /// </summary>
    /// <returns>HRESULT，0 表示成功。</returns>
    [LibraryImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")]
    private static partial int DwmSetWindowAttribute(nint windowHandle, int attribute, ref int value, int size);

    internal static int SetWindowAttribute(nint windowHandle, int attribute, int value, int size) {
        return DwmSetWindowAttribute(windowHandle, attribute, ref value, size);
    }
}
