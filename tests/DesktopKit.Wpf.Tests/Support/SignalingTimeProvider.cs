using Microsoft.Extensions.Time.Testing;

namespace CloudyWing.DesktopKit.Wpf.Tests.Support;

/// <summary>
/// 包住 <see cref="FakeTimeProvider" />，每建立一個計時器就記錄它的到期時間並發出訊號，讓測試在被測程式確實開始等待之後才推進模擬時間，
/// 不依賴執行緒排程或實際等待。
/// </summary>
internal sealed class SignalingTimeProvider : TimeProvider {
    private readonly FakeTimeProvider inner = new();
    private readonly Lock gate = new();
    private readonly Queue<TimeSpan> createdTimers = [];
    private readonly SemaphoreSlim created = new(0);

    public override long TimestampFrequency => inner.TimestampFrequency;

    public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

    public override DateTimeOffset GetUtcNow() {
        return inner.GetUtcNow();
    }

    public override long GetTimestamp() {
        return inner.GetTimestamp();
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) {
        ITimer timer = inner.CreateTimer(callback, state, dueTime, period);
        if (dueTime != Timeout.InfiniteTimeSpan) {
            lock (gate) {
                createdTimers.Enqueue(dueTime);
            }

            created.Release();
        }

        return timer;
    }

    internal void Advance(TimeSpan delta) {
        inner.Advance(delta);
    }

    /// <summary>
    /// 等到下一個計時器建立，並取得它的到期時間。
    /// </summary>
    internal async Task<TimeSpan> WaitForNextTimerAsync(CancellationToken cancellationToken) {
        await created.WaitAsync(cancellationToken);
        lock (gate) {
            return createdTimers.Dequeue();
        }
    }
}
