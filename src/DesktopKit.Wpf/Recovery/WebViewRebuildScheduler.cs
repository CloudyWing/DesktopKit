using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 決定何時重建 WebView：防抖、忙碌延後、丟棄、重建中的合併，以及顯示設定變更是否需要重建。
/// </summary>
/// <remarks>
/// <see cref="Trigger(string, bool)" /> 可由任何執行緒呼叫，狀態以單一鎖保護。計時器回呼不在 UI 執行緒，
/// 到期後經 <c>post</c> 回到 UI 執行緒再判定並重建；計時器回呼內的例外一律被攔下並記錄，不讓處理序終止。
/// </remarks>
internal sealed partial class WebViewRebuildScheduler {
    // 喚醒時螢幕分批回到系統，實測間隔可超過預設防抖時間。這段期間配置可能只是暫時不同，
    // 此時重建也可能使 WPF 繪圖執行緒失效，因此等到最後一次觸發後滿這段時間再決定。
    private static readonly TimeSpan DisplaySettleDelay = TimeSpan.FromSeconds(10);

    private readonly TimeProvider timeProvider;
    private readonly TimeSpan debounceDelay;
    private readonly TimeSpan busyRecheckDelay;
    private readonly Func<bool> isBusy;
    private readonly Func<bool> canRebuild;
    private readonly Func<IReadOnlyList<string>, Task> rebuild;
    private readonly Action<Action> post;
    private readonly ILogger logger;
    private readonly Func<DisplayChangeVerdict>? evaluateDisplayChange;
    private readonly Action? rebuildSkipped;
    private readonly Lock gate = new();
    private readonly List<string> reasons = [];
    private readonly ITimer timer;
    private long dueTimestamp;
    private long version;
    private long lastTriggerTimestamp;
    private bool hasUnconditionalTrigger;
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
        ILogger logger,
        Func<DisplayChangeVerdict>? evaluateDisplayChange = null,
        Action? rebuildSkipped = null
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
        this.evaluateDisplayChange = evaluateDisplayChange;
        this.rebuildSkipped = rebuildSkipped;
        timer = timeProvider.CreateTimer(OnTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// 登記一次重建觸發。每次觸發都把到期時間重設為現在加上防抖時間；<paramref name="skipDelay" /> 為 <see langword="true" /> 時為現在，
    /// 但仍受忙碌延後約束。重建進行中收到的觸發只加入待處理原因，重建結束後才經防抖重新排程。
    /// </summary>
    internal void Trigger(string reason, bool skipDelay = false) {
        Trigger(reason, skipDelay, false);
    }

    /// <summary>
    /// 登記一次重建觸發。<paramref name="isCheckRequired" /> 為 <see langword="true" /> 時，只有待處理的觸發全部如此，
    /// 到期時才先判斷是否需要重建。
    /// </summary>
    internal void Trigger(string reason, bool skipDelay, bool isCheckRequired) {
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
            lastTriggerTimestamp = timeProvider.GetTimestamp();
            if (!isCheckRequired) {
                hasUnconditionalTrigger = true;
            }

            if (!isRebuilding) {
                TimeSpan delay = skipDelay ? TimeSpan.Zero : debounceDelay;
                dueTimestamp = lastTriggerTimestamp + ToTimestampTicks(delay);
                armDelay = delay;
            }
        }

        // 先排程再記錄，記錄提供者擲出例外時，已登記的觸發仍會到期。
        if (armDelay is not null) {
            Arm(armDelay.Value);
        }

        LogTriggerReceived(reason);
    }

    /// <summary>
    /// 取消計時並丟棄待處理的觸發。之後的觸發不會有作用。
    /// </summary>
    internal void Stop() {
        lock (gate) {
            isStopped = true;
            ClearPending();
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

                ClearPending();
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

        if (!IsRebuildRequired(seenVersion)) {
            return;
        }

        string[] snapshot;
        lock (gate) {
            if (isStopped || isRebuilding || reasons.Count == 0 || version != seenVersion) {
                return;
            }

            snapshot = [.. reasons];
            ClearPending();
            isRebuilding = true;
        }

        _ = RunRebuildAsync(snapshot);
    }

    // 回傳 false 時這次到期已處理完畢：已略過重建、改為等待配置穩定，或被新的觸發取代。
    private bool IsRebuildRequired(long seenVersion) {
        if (evaluateDisplayChange is null) {
            return true;
        }

        lock (gate) {
            if (version != seenVersion || hasUnconditionalTrigger) {
                return true;
            }
        }

        DisplayChangeVerdict verdict;
        try {
            verdict = evaluateDisplayChange();
        } catch (Exception exception) {
            LogDisplayCheckFailed(exception);
            return true;
        }

        if (verdict == DisplayChangeVerdict.Presentable) {
            string skippedReasons;
            lock (gate) {
                if (version != seenVersion) {
                    return false;
                }

                skippedReasons = string.Join(", ", reasons);
                ClearPending();
            }

            LogRebuildSkipped(skippedReasons);
            rebuildSkipped?.Invoke();
            return false;
        }

        // 配置讀不到時無從得知是否穩定，不等待。
        if (verdict != DisplayChangeVerdict.ConfigurationUnknown && TryWaitForSettle(seenVersion, verdict)) {
            return false;
        }

        LogDisplayRebuildRequired(verdict);
        return true;
    }

    private bool TryWaitForSettle(long seenVersion, DisplayChangeVerdict verdict) {
        lock (gate) {
            if (version != seenVersion) {
                return true;
            }

            long now = timeProvider.GetTimestamp();
            long deadline = lastTriggerTimestamp + ToTimestampTicks(DisplaySettleDelay);
            if (now >= deadline) {
                return false;
            }

            // 與忙碌重查相同，期限與計時器在同一個鎖內設定。
            dueTimestamp = deadline;
            Arm(timeProvider.GetElapsedTime(now, deadline));
        }

        LogWaitingForSettle(verdict);
        return true;
    }

    private void ClearPending() {
        reasons.Clear();
        hasUnconditionalTrigger = false;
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

    [LoggerMessage(EventId = 4106, Level = LogLevel.Debug, Message = "收到重建觸發：{Reason}")]
    private partial void LogTriggerReceived(string reason);

    [LoggerMessage(EventId = 4107, Level = LogLevel.Information, Message = "螢幕配置沒變且畫面可呈現，略過重建，原因：{Reasons}")]
    private partial void LogRebuildSkipped(string reasons);

    [LoggerMessage(EventId = 4108, Level = LogLevel.Debug, Message = "等待螢幕配置穩定後再判斷是否重建，目前判斷結果：{Verdict}")]
    private partial void LogWaitingForSettle(DisplayChangeVerdict verdict);

    [LoggerMessage(EventId = 4109, Level = LogLevel.Information, Message = "顯示設定變更後需要重建 WebView，判斷結果：{Verdict}")]
    private partial void LogDisplayRebuildRequired(DisplayChangeVerdict verdict);

    [LoggerMessage(EventId = 4119, Level = LogLevel.Warning, Message = "判斷顯示設定變更後是否需要重建時擲出例外，視為需要重建。")]
    private partial void LogDisplayCheckFailed(Exception exception);
}
