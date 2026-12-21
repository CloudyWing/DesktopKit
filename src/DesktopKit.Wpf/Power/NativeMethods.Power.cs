using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Wpf;

internal static partial class NativeMethods {
    // 設定的是「呼叫執行緒」的執行需求，回傳 0 為失敗。
    [LibraryImport("kernel32.dll")]
    internal static partial uint SetThreadExecutionState(uint executionState);
}
