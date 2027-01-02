namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 把操作切到 UI 執行緒執行，<c>NotifyIcon</c> 必須在 UI 執行緒操作。
/// </summary>
internal interface IUiDispatcher {
    /// <summary>
    /// 取得 UI 執行緒是否已開始關閉。
    /// </summary>
    bool HasShutdownStarted { get; }

    void Invoke(Action action);

    T Invoke<T>(Func<T> function);
}
