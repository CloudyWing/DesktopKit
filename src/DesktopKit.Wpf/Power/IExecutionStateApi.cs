namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 設定執行緒執行需求的接縫，測試以假的實作取代；日後也可替換為其他實作。
/// </summary>
internal interface IExecutionStateApi {
    /// <summary>
    /// 設定呼叫執行緒的執行需求。
    /// </summary>
    /// <param name="flags">執行需求旗標。</param>
    /// <returns>成功時為 <see langword="true" />；失敗時為 <see langword="false" />。</returns>
    bool TrySet(uint flags);
}

/// <summary>
/// 執行需求旗標。
/// </summary>
internal static class ExecutionStateFlags {
    internal const uint Continuous = 0x80000000;
    internal const uint SystemRequired = 0x00000001;
    internal const uint DisplayRequired = 0x00000002;
}

/// <summary>
/// 以 <c>SetThreadExecutionState</c> 實作 <see cref="IExecutionStateApi" />。
/// </summary>
internal sealed class NativeExecutionStateApi : IExecutionStateApi {
    public bool TrySet(uint flags) {
        return NativeMethods.SetThreadExecutionState(flags) != 0;
    }
}
