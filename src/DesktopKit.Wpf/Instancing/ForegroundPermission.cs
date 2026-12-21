namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 允許指定程序設定前景視窗，讓第二個執行個體通知後，主要執行個體可以取得前景。
/// </summary>
internal static class ForegroundPermission {
    internal static void Allow(int processId) {
        _ = NativeMethods.AllowSetForegroundWindow(processId);
    }
}
