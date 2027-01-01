using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 一次重建的步驟記錄與 UI 執行緒監看。
/// </summary>
/// <remarks>
/// <see cref="Start" />、<see cref="Enter" />、<see cref="CaptureEnvironment" /> 與 <see cref="Dispose" /> 在 UI 執行緒呼叫；
/// 探測由執行緒集區的計時器發出，因此 UI 執行緒卡住時仍能寫出記錄。目前步驟與環境快照的讀寫都在同一把鎖內，
/// 寫記錄不持鎖，背景執行緒寫記錄時不會讓 UI 執行緒等待。
/// </remarks>
internal sealed partial class WebViewRebuildWatch : IDisposable {
    private static int lastRebuildId;

    private readonly TimeProvider timeProvider;
    private readonly ILogger logger;
    private readonly WebViewRebuildWatchOptions options;
    private readonly Func<WebViewRebuildEnvironment> readEnvironment;
    private readonly Func<Action, bool> tryPostProbe;
    private readonly Func<long> getTickCount64;
    private readonly Func<bool>? isUiShutdownStarted;
    private readonly int rebuildId;
    private readonly Lock gate = new();
    private StepState? currentStep;
    private WebViewRebuildEnvironment environment = new(null, null);
    private ITimer? timer;
    private long lastTickCount;
    private long? probeStartedAt;
    private bool isStopped;
    private int isTicking;

    internal WebViewRebuildWatch(
        TimeProvider timeProvider,
        ILogger logger,
        WebViewRebuildWatchOptions options,
        Func<WebViewRebuildEnvironment> readEnvironment,
        Func<Action, bool> tryPostProbe,
        Func<long>? getTickCount64 = null,
        Func<bool>? isUiShutdownStarted = null
    ) {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(readEnvironment);
        ArgumentNullException.ThrowIfNull(tryPostProbe);

        this.timeProvider = timeProvider;
        this.logger = logger;
        this.options = options;
        this.readEnvironment = readEnvironment;
        this.tryPostProbe = tryPostProbe;
        this.getTickCount64 = getTickCount64 ?? (() => Environment.TickCount64);
        this.isUiShutdownStarted = isUiShutdownStarted;
        // 放在非泛型型別，讓所有重建共用同一個序號。
        rebuildId = Interlocked.Increment(ref lastRebuildId);
    }

    /// <summary>
    /// 開始監看並保存環境快照。
    /// </summary>
    internal void Start() {
        try {
            lastTickCount = getTickCount64();

            // 先以不觸發的狀態建立，欄位指定完成後才啟動，回呼不會看到尚未指定的計時器。
            timer = timeProvider.CreateTimer(OnTick, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            timer.Change(options.ProbeInterval, options.ProbeInterval);
        } catch (Exception exception) {
            Stop();
            TryLog(() => LogWatchFailed(rebuildId, exception));
        }

        // 計時器啟動後才讀取，第一次讀取卡住 UI 執行緒時也能寫出記錄。
        CaptureEnvironment();
    }

    /// <summary>
    /// 重新讀取環境快照。讀取失敗時保存兩欄皆為未知的快照。
    /// </summary>
    internal void CaptureEnvironment() {
        StepState? previous;
        lock (gate) {
            previous = currentStep;
            currentStep = new StepState(WebViewRebuildStep.ReadEnvironment, timeProvider.GetTimestamp(), false);
        }

        WebViewRebuildEnvironment snapshot;
        try {
            snapshot = readEnvironment();
        } catch (Exception) {
            // 環境資料只供診斷，讀不到時記錄為未知，不中斷重建。
            snapshot = new WebViewRebuildEnvironment(null, null);
        }

        lock (gate) {
            environment = snapshot;
            currentStep = previous;
        }
    }

    /// <summary>
    /// 結束進行中的步驟並開始下一個步驟。
    /// </summary>
    /// <param name="step">下一個步驟。</param>
    internal void Enter(WebViewRebuildStep step) {
        // 直接換成新步驟，探測不會看到兩個步驟之間的空值。
        CompleteStep(SwapStep(new StepState(step, timeProvider.GetTimestamp(), true)));
        TryLog(() => LogStepStarted(rebuildId, step));
    }

    /// <summary>
    /// 結束最後一個步驟並停止監看，不等待執行中的回呼。
    /// </summary>
    public void Dispose() {
        Stop();
        CompleteStep(SwapStep(null));
    }

    private StepState? SwapStep(StepState? next) {
        lock (gate) {
            StepState? previous = currentStep;
            currentStep = next;
            return previous;
        }
    }

    private void CompleteStep(StepState? completed) {
        if (completed is not { IsLogged: true } step) {
            return;
        }

        double milliseconds = timeProvider.GetElapsedTime(step.StartedAt).TotalMilliseconds;
        TryLog(() => LogStepCompleted(rebuildId, step.Step, milliseconds));
    }

    private static void TryLog(Action log) {
        try {
            log();
        } catch (Exception) {
            // 監看只供診斷，記錄器失敗時不得中斷重建，也不得讓例外離開計時器回呼。
        }
    }

    private void Stop() {
        lock (gate) {
            isStopped = true;
            timer?.Dispose();
        }
    }

    private void OnTick(object? state) {
        if (Interlocked.Exchange(ref isTicking, 1) != 0) {
            return;
        }

        try {
            Probe();
        } catch (Exception exception) {
            Stop();
            TryLog(() => LogWatchFailed(rebuildId, exception));
        } finally {
            Volatile.Write(ref isTicking, 0);
        }
    }

    private void Probe() {
        long tickCount = getTickCount64();
        bool shouldPost = false;
        UnresponsiveReport? report = null;

        lock (gate) {
            if (isStopped) {
                return;
            }

            StepState? step = currentStep;
            WebViewRebuildEnvironment snapshot = environment;

            // 在取得步驟之後才讀取時間，步驟經過時間不會是負值。
            long now = timeProvider.GetTimestamp();
            bool isResumed = tickCount - lastTickCount > options.ResumeGap.TotalMilliseconds;
            lastTickCount = tickCount;
            if (isResumed) {
                // 睡眠期間的時間不算等待，重新起算。
                if (probeStartedAt is not null) {
                    probeStartedAt = now;
                }

                return;
            }

            if (probeStartedAt is not { } startedAt) {
                // 投遞前先標記，探測在投遞返回前就被處理時才清得掉。
                probeStartedAt = now;
                shouldPost = true;
            } else {
                // 關閉中的 UI 執行緒不再處理探測，不代表停止回應。
                if (isUiShutdownStarted?.Invoke() == true) {
                    Stop();
                    return;
                }

                TimeSpan waited = timeProvider.GetElapsedTime(startedAt, now);
                if (waited >= options.UnresponsiveThreshold) {
                    report = new UnresponsiveReport(
                        waited,
                        step?.Step,
                        step is null ? TimeSpan.Zero : timeProvider.GetElapsedTime(step.StartedAt, now),
                        snapshot
                    );
                    Stop();
                }
            }
        }

        if (shouldPost && !tryPostProbe(OnProbeHandled)) {
            Stop();
        }

        if (report is not null) {
            ReportUnresponsive(report);
        }
    }

    private void OnProbeHandled() {
        lock (gate) {
            probeStartedAt = null;
        }
    }

    private void ReportUnresponsive(UnresponsiveReport report) {
        LogUnresponsive(
            rebuildId,
            report.Waited.TotalSeconds,
            report.Step,
            report.StepElapsed.TotalSeconds,
            report.Environment.MonitorCount?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "未知",
            report.Environment.IsFrontBufferAvailable switch {
                true => "可用",
                false => "不可用",
                null => "未知"
            }
        );
    }

    [LoggerMessage(EventId = 4121, Level = LogLevel.Debug, Message = "重建 {RebuildId} 開始步驟 {Step}")]
    private partial void LogStepStarted(int rebuildId, WebViewRebuildStep step);

    [LoggerMessage(EventId = 4122, Level = LogLevel.Debug, Message = "重建 {RebuildId} 結束步驟 {Step}，耗時 {Milliseconds} 毫秒")]
    private partial void LogStepCompleted(int rebuildId, WebViewRebuildStep step, double milliseconds);

    [LoggerMessage(
        EventId = 4123,
        Level = LogLevel.Error,
        Message = "重建 {RebuildId} 期間 UI 執行緒已 {WaitedSeconds:F1} 秒沒有回應，最後觀測到的步驟為 {Step}（已經過 {StepSeconds:F1} 秒），螢幕數量 {MonitorCount}，緩衝區狀態 {FrontBuffer}"
    )]
    private partial void LogUnresponsive(
        int rebuildId,
        double waitedSeconds,
        WebViewRebuildStep? step,
        double stepSeconds,
        string monitorCount,
        string frontBuffer
    );

    [LoggerMessage(EventId = 4124, Level = LogLevel.Warning, Message = "重建 {RebuildId} 的監看失敗，已停止監看")]
    private partial void LogWatchFailed(int rebuildId, Exception exception);

    private sealed record StepState(WebViewRebuildStep Step, long StartedAt, bool IsLogged);

    private sealed record UnresponsiveReport(
        TimeSpan Waited,
        WebViewRebuildStep? Step,
        TimeSpan StepElapsed,
        WebViewRebuildEnvironment Environment
    );
}
