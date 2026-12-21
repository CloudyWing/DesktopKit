namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 防抖儲存的計時邏輯：每次變更把到期時間重設為延遲之後，到期時呼叫委派一次。以 <see cref="TimeProvider" /> 計時，與 WPF 分離。
/// </summary>
/// <remarks>
/// 委派在計時器執行緒呼叫，擲出的例外不會被攔截，呼叫端的委派必須自行處理例外並切回需要的執行緒。
/// </remarks>
internal sealed class WindowPlacementSaveScheduler : IDisposable {
    private readonly Lock sync = new();
    private readonly ITimer timer;
    private readonly TimeSpan delay;
    private bool isDisposed;

    internal WindowPlacementSaveScheduler(TimeProvider timeProvider, TimeSpan delay, Action onDue) {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(onDue);
        ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);

        this.delay = delay;
        timer = timeProvider.CreateTimer(_ => onDue(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// 通知有變更，到期時間重設為 <c>SaveDelay</c> 之後。
    /// </summary>
    internal void NotifyChanged() {
        lock (sync) {
            if (isDisposed) {
                return;
            }

            timer.Change(delay, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose() {
        lock (sync) {
            if (isDisposed) {
                return;
            }

            isDisposed = true;
            timer.Dispose();
        }
    }
}
