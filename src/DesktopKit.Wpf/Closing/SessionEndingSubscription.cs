using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 訂閱 <see cref="Application.SessionEnding" />。
/// </summary>
internal static class SessionEndingSubscription {
    /// <summary>
    /// 訂閱目前 <see cref="Application" /> 的工作階段結束事件。
    /// </summary>
    /// <param name="dispatcher">視窗所屬的 dispatcher。</param>
    /// <param name="handler">事件處理常式。</param>
    /// <returns>
    /// 取消訂閱用的物件。沒有 <see cref="Application" />、<see cref="Application" /> 屬於另一個 dispatcher，
    /// 或目前執行緒不是該 dispatcher 時為 <see langword="null" />。
    /// </returns>
    internal static IDisposable? TrySubscribe(Dispatcher dispatcher, Action<CancelEventArgs> handler) {
        Application? application = Application.Current;
        // 事件的訂閱只能在 Application 的執行緒進行，等待作業時推動的訊息迴圈也必須是視窗所屬的那一個。
        if (application is null || application.Dispatcher != dispatcher || !dispatcher.CheckAccess()) {
            return null;
        }

        SessionEndingCancelEventHandler subscription = (_, e) => handler(e);
        application.SessionEnding += subscription;
        return new Subscription(application, subscription);
    }

    private sealed class Subscription : IDisposable {
        private readonly Application application;
        private readonly SessionEndingCancelEventHandler handler;

        public Subscription(Application application, SessionEndingCancelEventHandler handler) {
            this.application = application;
            this.handler = handler;
        }

        public void Dispose() {
            if (application.CheckAccess()) {
                application.SessionEnding -= handler;
                return;
            }

            _ = application.Dispatcher.BeginInvoke(() => application.SessionEnding -= handler);
        }
    }
}
