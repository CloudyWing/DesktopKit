using System.Windows.Threading;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 WPF 的 <see cref="Dispatcher" /> 實作的 UI 執行緒切換。
/// </summary>
internal sealed class WpfUiDispatcher : IUiDispatcher {
    private readonly Dispatcher dispatcher;

    internal WpfUiDispatcher(Dispatcher dispatcher) {
        this.dispatcher = dispatcher;
    }

    public bool HasShutdownStarted => dispatcher.HasShutdownStarted;

    public void Invoke(Action action) {
        if (dispatcher.CheckAccess()) {
            action();
            return;
        }

        dispatcher.Invoke(action);
    }

    public T Invoke<T>(Func<T> function) {
        return dispatcher.CheckAccess() ? function() : dispatcher.Invoke(function);
    }
}
