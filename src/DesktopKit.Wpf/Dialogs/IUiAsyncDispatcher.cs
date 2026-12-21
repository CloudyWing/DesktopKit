using System.Windows;
using System.Windows.Threading;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 非同步的 UI 執行緒切換接縫。與 <see cref="IUiDispatcher" /> 不同，呼叫端不會被 UI 執行緒上的模態對話框阻塞。
/// </summary>
internal interface IUiAsyncDispatcher {
    /// <summary>
    /// 取得目前執行緒是否為 UI 執行緒。
    /// </summary>
    /// <returns>是 UI 執行緒時為 <see langword="true" />。</returns>
    bool CheckAccess();

    bool HasShutdownStarted { get; }

    /// <summary>
    /// 在 UI 執行緒執行函式；已在 UI 執行緒時直接在原地執行。
    /// </summary>
    Task<T> InvokeAsync<T>(Func<T> function);
}

/// <summary>
/// 以 <see cref="Application.Current" /> 的 <see cref="Dispatcher" /> 實作 <see cref="IUiAsyncDispatcher" />，
/// 每次呼叫才讀取 <see cref="Application.Current" />，因此建構時 <c>Application</c> 不必存在。
/// </summary>
internal sealed class WpfUiAsyncDispatcher : IUiAsyncDispatcher {
    public bool HasShutdownStarted => GetDispatcher().HasShutdownStarted;

    public bool CheckAccess() {
        return GetDispatcher().CheckAccess();
    }

    public Task<T> InvokeAsync<T>(Func<T> function) {
        Dispatcher dispatcher = GetDispatcher();
        if (!dispatcher.CheckAccess()) {
            return dispatcher.InvokeAsync(function).Task;
        }

        try {
            return Task.FromResult(function());
        } catch (Exception exception) {
            return Task.FromException<T>(exception);
        }
    }

    private static Dispatcher GetDispatcher() {
        Application application = Application.Current
            ?? throw new InvalidOperationException("必須在 Application 建立之後才能使用系統對話框與剪貼簿。");
        return application.Dispatcher;
    }
}
