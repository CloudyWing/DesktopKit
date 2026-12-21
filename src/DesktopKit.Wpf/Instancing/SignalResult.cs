namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 通知既有執行個體的結果。
/// </summary>
internal readonly record struct SignalResult(bool IsAccepted, int ServerProcessId) {
    internal static SignalResult NoResponse => default;

    internal static SignalResult Accepted(int serverProcessId) {
        return new SignalResult(true, serverProcessId);
    }
}
