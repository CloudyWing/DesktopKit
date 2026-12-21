using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 決定何時重建 WebView：防抖、忙碌延後、丟棄與重建中的合併。
/// </summary>
/// <remarks>
/// <see cref="Trigger" /> 可由任何執行緒呼叫，狀態以單一鎖保護。計時器回呼不在 UI 執行緒，
/// 到期後經 <c>post</c> 回到 UI 執行緒再判定並重建；計時器回呼內的例外一律被攔下並記錄，不讓處理序終止。
/// </remarks>
internal sealed partial class WebViewRebuildScheduler {
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan debounceDelay;
    private readonly TimeSpan busyRecheckDelay;
    private readonly Func<bool> isBusy;
    private readonly Func<bool> canRebuild;
    private readonly Func<IReadOnlyList<string>, Task> rebuild;
    private readonly Action<Action> post;
    private readonly ILogger logger;
    private readonly Lock gate = new();
    private readonly List<string> reasons = [];
    private readonly ITimer timer;
    private long dueTimestamp;
    private long version;
    private bool isRebuilding;
    private bool isStopped;

    internal WebViewRebuildScheduler(
        TimeProvider timeProvider,
        TimeSpan debounceDelay,
        TimeSpan busyRecheckDelay,
        Func<bool> isBusy,
        Func<bool> canRebuild,
        Func<IReadOnlyList<string>, Task> rebuild,
        Action<Action> post,
        ILogger logger
    ) {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(isBusy);
        ArgumentNullException.ThrowIfNull(canRebuild);
        ArgumentNullException.ThrowIfNull(rebuild);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(logger);

        this.timeProvider = timeProvider;
        this.debounceDelay = debounceDelay;
        this.busyRecheckDelay = busyRecheckDelay;
        this.isBusy = isBusy;
        this.canRebuild = canRebuild;
        this.rebuild = rebuild;
        this.post = post;
        this.logger = logger;
        timer = timeProvider.CreateTimer(OnTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// 登記一次重建觸發。每次觸發都把到期時間重設為現在加上防抖時間；<paramref name="skipDelay" /> 為 <see langword="true" /> 時為現在，
    /// 但仍受忙碌延後約束。重建進行中收到的觸發只加入待處理原因，重建結束後才經防抖重新排程。
    /// </summary>
    internal void Trigger(string reason, bool skipDelay = false) {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        TimeSpan? armDelay = null;
        lock (gate) {
            if (isStopped) {
                return;
            }

            if (!reasons.Contains(reason)) {
                reasons.Add(reason);
            }

            // 每次觸發都使先前取得的到期判定失效，避免舊的到期回呼提早消耗這次觸發。
            version++;

            if (isRebuilding) {
                return;
            }

            TimeSpan delay = skipDelay ? TimeSpan.Zero : debounceDelay;
            dueTimestamp = timeProvider.GetTimestamp() + ToTimestampTicks(delay);
            armDelay = delay;
        }

        Arm(armDelay.Value);
    }

    /// <summary>
    /// 取消計時並丟棄待處理的觸發。之後的觸發不會有作用。
    /// </summary>
    internal void Stop() {
        lock (gate) {
            isStopped = true;
            reasons.Clear();
        }

        timer.Dispose();
    }

    private void Arm(TimeSpan delay) {
        if (delay <= TimeSpan.Zero) {
            Post();
            return;
        }

        try {
            timer.Change(delay, Timeout.InfiniteTimeSpan);
        } catch (ObjectDisposedException) {
            // Stop 已釋放計時器，之後的排程沒有作用。
        }
    }

    private void OnTimer(object? state) {
        Post();
    }

    private void Post() {
        try {
            post(OnDue);
        } catch (Exception exception) {
            // 計時器回呼不在 UI 執行緒，例外若未攔下會使處理序終止。
            LogTimerCallbackFailed(exception);
        }
    }

    private void OnDue() {
        try {
            DueCore();
        } catch (Exception exception) {
            LogTimerCallbackFailed(exception);
        }
    }

    private void DueCore() {
        TimeSpan? rearmDelay = null;
        long seenVersion;
        lock (gate) {
            if (isStopped || isRebuilding || reasons.Count == 0) {
                return;
            }

            seenVersion = version;

            long now = timeProvider.GetTimestamp();
            if (now < dueTimestamp) {
                // 這個到期通知早於最後一次觸發重設的到期時間，繼續等待剩餘時間。
                rearmDelay = timeProvider.GetElapsedTime(now, dueTimestamp);
            }
        }

        if (rearmDelay is not null) {
            Arm(rearmDelay.Value);
            return;
        }

        // canRebuild 與 IsBusy 是 App 提供的判斷，執行期間可能有新的觸發重設期限。
        // 之後的每個步驟都核對版本，期限被移動時放棄這次到期，由新觸發自己排程的到期處理。
        if (!canRebuild()) {
            lock (gate) {
                if (version != seenVersion) {
                    return;
                }

                reasons.Clear();
            }

            LogRebuildDiscarded();
            return;
        }

        if (IsBusy()) {
            lock (gate) {
                if (version != seenVersion) {
                    return;
                }

                // 期限與計時器在同一個鎖內設定。核對版本之後若釋放鎖才排程，新觸發可能已重設較早的期限與計時器，
                // 稍後的忙碌重查會把它覆蓋成較晚的時間。
                dueTimestamp = timeProvider.GetTimestamp() + ToTimestampTicks(busyRecheckDelay);
                Arm(busyRecheckDelay);
            }

            return;
        }

        string[] snapshot;
        lock (gate) {
            if (isStopped || isRebuilding || reasons.Count == 0 || version != seenVersion) {
                return;
            }

            snapshot = [.. reasons];
            reasons.Clear();
            isRebuilding = true;
        }

        _ = RunRebuildAsync(snapshot);
    }

    private bool IsBusy() {
        try {
            return isBusy();
        } catch (Exception exception) {
            // App 提供的判斷式失敗時視為不忙碌，避免重建被永遠延後。
            LogBusyCheckFailed(exception);
            return false;
        }
    }

    private async Task RunRebuildAsync(IReadOnlyList<string> snapshot) {
        try {
            LogRebuildStarted(string.Join(", ", snapshot));
            await rebuild(snapshot).ConfigureAwait(false);
        } catch (Exception exception) {
            // 復原流程本身的失敗只記錄，不讓程式結束，之後的觸發仍可排程。
            LogRebuildFailed(exception);
        } finally {
            TimeSpan? armDelay = null;
            lock (gate) {
                isRebuilding = false;
                if (!isStopped && reasons.Count > 0) {
                    dueTimestamp = timeProvider.GetTimestamp() + ToTimestampTicks(debounceDelay);
                    armDelay = debounceDelay;
                }
            }

            if (armDelay is not null) {
                Arm(armDelay.Value);
            }
        }
    }

    private long ToTimestampTicks(TimeSpan delay) {
        return (long)(delay.TotalSeconds * timeProvider.TimestampFrequency);
    }

    [LoggerMessage(EventId = 4101, Level = LogLevel.Error, Message = "重建 WebView 失敗。")]
    private partial void LogRebuildFailed(Exception exception);

    [LoggerMessage(EventId = 4102, Level = LogLevel.Warning, Message = "判斷 App 是否忙碌時擲出例外，視為不忙碌。")]
    private partial void LogBusyCheckFailed(Exception exception);

    [LoggerMessage(EventId = 4103, Level = LogLevel.Information, Message = "開始重建 WebView，原因：{Reasons}")]
    private partial void LogRebuildStarted(string reasons);

    [LoggerMessage(EventId = 4104, Level = LogLevel.Information, Message = "視窗已關閉或無法重建，丟棄這次重建。")]
    private partial void LogRebuildDiscarded();

    [LoggerMessage(EventId = 4105, Level = LogLevel.Error, Message = "處理重建排程的計時器回呼時擲出例外。")]
    private partial void LogTimerCallbackFailed(Exception exception);
}
