using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 關閉流程的狀態機：決定一次 <c>Window.Closing</c> 要放行、隱藏到系統匣，或先執行關閉前的非同步作業。
/// </summary>
/// <remarks>
/// <see cref="OnClosing" /> 是同步方法，呼叫端必須在第一個 await 之前依回傳值設定 <c>e.Cancel</c>，否則 WPF 會繼續關閉視窗。
/// 非同步作業在內部啟動，完成後可能在 UI 執行緒以外的執行緒繼續，因此旗標以鎖保護，視窗操作交給 <see cref="ICloseSurface" /> 處理執行緒。
/// 設定 <see cref="WindowCloseOptions.BusyCoordinator" /> 時，關閉作業依序是停止接受新作業、等待進行中的作業結束、執行
/// <see cref="WindowCloseOptions.ShutdownAsync" />，整段共用同一個逾時；停止接受在第一個 await 之前同步完成。
/// 本類別不使用 async void，所有例外都在內部攔下並記錄。
/// 工作階段結束由 <see cref="EndSessionAsync" /> 處理：沿用同一個關閉流程，期間不操作視窗也不顯示提示；
/// 工作階段沒有結束時由 <see cref="CancelSessionEnding" /> 重設。
/// </remarks>
internal sealed partial class CloseCoordinator {
    private readonly ICloseSurface surface;
    private readonly Func<bool>? tryShowTray;
    private readonly WindowCloseOptions options;
    private readonly TimeProvider timeProvider;
    private readonly ILogger logger;
    private readonly Lock gate = new();
    private bool exitRequested;
    private bool closeInProgress;
    private bool closeAllowed;
    private bool sessionEnding;
    private bool closeRequestedDuringSessionEnding;
    private bool exitRequestedDuringSessionEnding;
    private CloseFlow? activeFlow;

    internal CloseCoordinator(
        ICloseSurface surface,
        Func<bool>? tryShowTray,
        WindowCloseOptions options,
        TimeProvider timeProvider,
        ILogger logger
    ) {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        options.Validate();

        this.surface = surface;
        this.tryShowTray = tryShowTray;
        this.options = options;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    /// <summary>
    /// 取得關閉流程是否進行中：關閉前的非同步作業正在執行，或視窗已被放行即將關閉。供宿主判斷此時不應重建。
    /// </summary>
    internal bool IsCloseInProgress {
        get {
            lock (gate) {
                return closeInProgress || closeAllowed;
            }
        }
    }

    /// <summary>
    /// 取得使用者是否已要求結束，或關閉流程是否進行中（關閉前的非同步作業正在執行，或視窗已被放行即將關閉）。
    /// 關閉作業逾時或失敗而還原視窗後恢復為 <see langword="false" />。可由任何執行緒讀取。
    /// </summary>
    internal bool IsExitRequestedOrClosing {
        get {
            lock (gate) {
                return exitRequested || closeInProgress || closeAllowed;
            }
        }
    }

    /// <summary>
    /// 要求真正結束：略過縮到系統匣，直接走結束流程。
    /// </summary>
    internal void RequestExit() {
        lock (gate) {
            exitRequested = true;
            exitRequestedDuringSessionEnding = sessionEnding;
        }

        surface.RequestClose();
    }

    /// <summary>
    /// 工作階段即將結束時啟動關閉流程，流程已在進行中時等待同一個流程。必須在 UI 執行緒呼叫。
    /// </summary>
    /// <returns>
    /// 流程完成、失敗或超過 <see cref="WindowCloseOptions.SessionEndingShutdownTimeout" /> 時完成的工作，不會失敗。
    /// </returns>
    internal Task EndSessionAsync() {
        if (options.SessionEndingShutdownTimeout is not { } timeout || timeout <= TimeSpan.Zero) {
            return Task.CompletedTask;
        }

        // 超過計時器上限的值會讓建立逾時來源時擲出例外，流程因此不等待就放行。
        if (timeout > TimerLimits.Max) {
            timeout = TimerLimits.Max;
        }

        CloseFlow flow;
        bool isNewFlow = false;
        lock (gate) {
            if (closeAllowed) {
                return Task.CompletedTask;
            }

            sessionEnding = true;
            if (activeFlow is null) {
                if (options.ShutdownAsync is null && options.BusyCoordinator is null) {
                    closeAllowed = true;
                    return Task.CompletedTask;
                }

                activeFlow = new CloseFlow(timeout);
                closeInProgress = true;
                isNewFlow = true;
            }

            flow = activeFlow;
        }

        if (!isNewFlow) {
            return WaitForActiveFlowAsync(flow, timeout);
        }

        _ = RunShutdownAsync(flow);
        return flow.Completion.Task;
    }

    /// <summary>
    /// 工作階段沒有結束時恢復接受新作業並重設狀態，之後可以照常關閉。使用者先前要求的關閉仍在進行或已完成時，
    /// 改為接續那一次關閉；等待期間才要求的關閉則重新提出。必須在 UI 執行緒呼叫。
    /// </summary>
    internal void CancelSessionEnding() {
        IBusyCoordinator? busyCoordinator;
        bool continuesUserClose;
        bool isUserCloseCompleted;
        bool isCloseRequested;
        lock (gate) {
            if (!sessionEnding) {
                return;
            }

            busyCoordinator = activeFlow?.BusyCoordinator;
            continuesUserClose = activeFlow is { SessionTimeout: null, HasFailed: false };
            isUserCloseCompleted = continuesUserClose && activeFlow!.HasSucceeded;
            if (continuesUserClose) {
                sessionEnding = false;
                closeAllowed = isUserCloseCompleted;
                closeRequestedDuringSessionEnding = false;
                exitRequestedDuringSessionEnding = false;
            }
        }

        LogSessionEndCancelled();
        if (continuesUserClose) {
            // 仍在執行時由流程自己關閉視窗或還原。
            if (isUserCloseCompleted) {
                surface.RequestClose();
            }

            return;
        }

        ResumeAccepting(busyCoordinator);
        lock (gate) {
            sessionEnding = false;
            closeAllowed = false;
            closeInProgress = false;
            exitRequested = exitRequestedDuringSessionEnding;
            isCloseRequested = closeRequestedDuringSessionEnding || exitRequestedDuringSessionEnding;
            closeRequestedDuringSessionEnding = false;
            exitRequestedDuringSessionEnding = false;
            activeFlow = null;
        }

        if (isCloseRequested) {
            surface.RequestClose();
        }
    }

    internal ClosingAction OnClosing() {
        lock (gate) {
            if (closeAllowed) {
                return ClosingAction.AllowClose;
            }

            if (closeInProgress) {
                closeRequestedDuringSessionEnding |= sessionEnding;
                return ClosingAction.CancelAndIgnore;
            }
        }

        CloseBehavior behavior = ResolveBehavior();
        bool isExitRequested;
        lock (gate) {
            isExitRequested = exitRequested;
        }

        if (behavior == CloseBehavior.MinimizeToTray && !isExitRequested) {
            return MinimizeToTray();
        }

        if (options.ShutdownAsync is null && options.BusyCoordinator is null) {
            return ClosingAction.AllowClose;
        }

        CloseFlow flow;
        lock (gate) {
            if (closeAllowed) {
                return ClosingAction.AllowClose;
            }

            if (closeInProgress) {
                return ClosingAction.CancelAndIgnore;
            }

            closeInProgress = true;
            flow = activeFlow = new CloseFlow(null);
        }

        _ = RunShutdownAsync(flow);
        return ClosingAction.Cancel;
    }

    private CloseBehavior ResolveBehavior() {
        CloseBehavior behavior;
        try {
            behavior = options.BehaviorProvider?.Invoke() ?? options.Behavior;
        } catch (Exception exception) {
            // 寧可結束程式，也不讓使用者因為判斷式失敗而關不掉視窗。
            LogBehaviorProviderFailed(exception);
            return CloseBehavior.Exit;
        }

        if (!Enum.IsDefined(behavior)) {
            LogBehaviorUndefined((int)behavior);
            return CloseBehavior.Exit;
        }

        return behavior;
    }

    private ClosingAction MinimizeToTray() {
        bool isTrayShown = false;
        if (tryShowTray is not null) {
            try {
                isTrayShown = tryShowTray();
            } catch (Exception exception) {
                LogTrayFailed(exception);
            }
        }

        if (!isTrayShown) {
            NotifyTrayUnavailable();
            return ClosingAction.CancelAndKeepOpen;
        }

        try {
            surface.Hide();
        } catch (Exception exception) {
            LogHideFailed(exception);
            PostRestore((options.TrayUnavailableMessage ?? WpfTexts.TrayUnavailableMessage));
            return ClosingAction.CancelAndKeepOpen;
        }

        return ClosingAction.Cancel;
    }

    private void NotifyTrayUnavailable() {
        surface.ShowNotice((options.TrayUnavailableMessage ?? WpfTexts.TrayUnavailableMessage), options.NoticeTitle);
    }

    private async Task RunShutdownAsync(CloseFlow flow) {
        // 還原時恢復接受的對象必須是停止接受的同一個實例，不重新讀取選項。
        IBusyCoordinator? busyCoordinator = null;
        Task? shutdownTask = null;
        CancellationTokenSource? timeout = null;
        try {
            TimeSpan limit = flow.SessionTimeout ?? options.ShutdownTimeout;
            long startedAt = timeProvider.GetTimestamp();
            // 建構逾時來源可能因時間上限過大而擲出例外，必須在 try 內，才會走失敗路徑還原視窗。
            timeout = new(limit, timeProvider);

            // 停止接受必須在第一個 await 之前同步完成，使用者按下關閉後不會再有新作業進入。
            busyCoordinator = options.BusyCoordinator;
            if (busyCoordinator is not null) {
                flow.BusyCoordinator = busyCoordinator;
                busyCoordinator.StopAccepting(new StopAcceptingOptions {
                    CancelActiveOperations = options.CancelActiveOperationsOnClose
                });
                LogStoppedAccepting();
            }

            shutdownTask = RunSequenceAsync(busyCoordinator, options.ShutdownAsync, timeout.Token);
            ObserveFault(shutdownTask);

            // 取消權杖只在作業配合時有效；WaitAsync 另外保證作業不配合時，逾時後仍能還原視窗。
            if (flow.SessionTimeout is not null) {
                // 系統給的回應時間固定，同步執行的部分已用掉的時間必須扣除。
                TimeSpan remaining = limit - timeProvider.GetElapsedTime(startedAt);
                limit = remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
            }

            await shutdownTask.WaitAsync(limit, timeProvider).ConfigureAwait(false);
            Succeed(flow);
        } catch (Exception exception) {
            Fail(flow, exception, IsTimeout(exception, timeout, shutdownTask), busyCoordinator);
        } finally {
            timeout?.Dispose();
            flow.Completion.TrySetResult();
        }
    }

    private void Succeed(CloseFlow flow) {
        bool isSessionEnding;
        lock (gate) {
            // 工作階段沒有結束而重設狀態後，先前的流程不再影響狀態。
            if (activeFlow != flow) {
                return;
            }

            closeAllowed = true;
            flow.HasSucceeded = true;
            isSessionEnding = sessionEnding;
        }

        // 工作階段結束時由 Application.Shutdown 關閉視窗，這裡再關閉會讓 App 在事件處理常式返回前就結束。
        if (!isSessionEnding) {
            surface.RequestClose();
        }
    }

    private void Fail(CloseFlow flow, Exception exception, bool isTimeout, IBusyCoordinator? busyCoordinator) {
        bool isSessionEnding;
        lock (gate) {
            if (activeFlow != flow) {
                return;
            }

            flow.HasFailed = true;
            isSessionEnding = sessionEnding;
            if (isSessionEnding) {
                closeAllowed = true;
            }
        }

        if (isSessionEnding) {
            if (isTimeout) {
                LogSessionEndingTimedOut();
            } else {
                LogSessionEndingFailed(exception);
            }

            return;
        }

        if (isTimeout) {
            LogShutdownTimedOut();
            Restore((options.ShutdownTimedOutMessage ?? WpfTexts.ShutdownTimedOutMessage), busyCoordinator);
            return;
        }

        LogShutdownFailed(exception);
        Restore((options.ShutdownFailedMessage ?? WpfTexts.ShutdownFailedMessage), busyCoordinator);
    }

    // 使用者啟動的流程仍在執行時，以工作階段結束的時限等待它；超過時限只記錄並放行。
    private async Task WaitForActiveFlowAsync(CloseFlow flow, TimeSpan timeout) {
        try {
            await flow.Completion.Task.WaitAsync(timeout, timeProvider).ConfigureAwait(false);
        } catch (TimeoutException) {
            LogSessionEndingTimedOut();
        }

        lock (gate) {
            if (sessionEnding && (activeFlow == flow || activeFlow is null)) {
                closeAllowed = true;
            }
        }
    }

    // 只有逾時造成的取消與逾時例外才走逾時路徑。逾時取消來源已觸發時，兩種例外都是逾時的結果；
    // 逾時取消來源尚未觸發時，等待逾時的 TimeoutException 要求關閉作業仍未結束，作業自己擲出的取消或逾時例外屬於失敗。
    private static bool IsTimeout(Exception exception, CancellationTokenSource? timeout, Task? shutdownTask) {
        if (timeout is null) {
            return false;
        }

        if (timeout.IsCancellationRequested) {
            return exception is OperationCanceledException or TimeoutException;
        }

        return exception is TimeoutException && shutdownTask is { IsCompleted: false };
    }

    // 先等待協調器的作業結束，再執行 App 的關閉作業。協調器為 null 或已閒置時，WaitForIdleAsync 同步完成，
    // ShutdownAsync 的同步段在呼叫端的執行緒上進入；協調器有進行中的作業時，WaitForIdleAsync 尚未完成，
    // ShutdownAsync 改在作業結束時續行的執行緒（不保證是 UI 執行緒）上進入，ShutdownAsync 不可假設自己在 UI 執行緒執行。
    private static async Task RunSequenceAsync(
        IBusyCoordinator? busyCoordinator,
        Func<CancellationToken, Task>? shutdownAsync,
        CancellationToken cancellationToken
    ) {
        if (busyCoordinator is not null) {
            await busyCoordinator.WaitForIdleAsync(cancellationToken).ConfigureAwait(false);
        }

        if (shutdownAsync is not null) {
            await shutdownAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // 失敗或逾時時重設旗標，使用者可再試一次。恢復接受必須在清除旗標之前：清除之後第二次關閉流程可能已經
    // 停止接受，這裡才恢復會撤銷第二次流程的停止。
    private void Restore(string message, IBusyCoordinator? busyCoordinator) {
        ResumeAccepting(busyCoordinator);
        lock (gate) {
            closeInProgress = false;
            exitRequested = false;
            activeFlow = null;
        }

        PostRestore(message);
    }

    // 在顯示視窗之前恢復接受新作業，使還原後的視窗可以立即使用；恢復失敗只記錄，仍然還原視窗。
    private void ResumeAccepting(IBusyCoordinator? busyCoordinator) {
        if (busyCoordinator is null) {
            return;
        }

        try {
            busyCoordinator.ResumeAccepting();
            LogResumedAccepting();
        } catch (Exception exception) {
            LogResumeAcceptingFailed(exception);
        }
    }

    // 關閉作業同步失敗時，這裡仍在 Window.Closing 處理期間，Window.Show 不能在此呼叫；
    // 其他路徑也可能在非 UI 執行緒，因此一律延後到目前的處理結束之後再顯示視窗與通知。
    private void PostRestore(string message) {
        try {
            surface.Post(() => {
                // 排入之後、執行之前可能收到工作階段結束，此時不顯示視窗與提示。
                lock (gate) {
                    if (sessionEnding) {
                        return;
                    }
                }

                try {
                    surface.Show();
                } catch (Exception exception) {
                    LogRestoreFailed(exception);
                }

                try {
                    surface.ShowNotice(message, options.NoticeTitle);
                } catch (Exception exception) {
                    LogRestoreFailed(exception);
                }
            });
        } catch (Exception exception) {
            LogRestoreFailed(exception);
        }
    }

    // 放棄等待的作業之後若才失敗，需要觀察例外，避免出現未觀察的工作例外。
    private static void ObserveFault(Task task) {
        _ = task.ContinueWith(
            static completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
    }

    [LoggerMessage(EventId = 4401, Level = LogLevel.Warning, Message = "判斷關閉行為的委派擲出例外，視為結束程式。")]
    private partial void LogBehaviorProviderFailed(Exception exception);

    [LoggerMessage(EventId = 4402, Level = LogLevel.Warning, Message = "判斷關閉行為的結果是未定義的值 {Value}，視為結束程式。")]
    private partial void LogBehaviorUndefined(int value);

    [LoggerMessage(EventId = 4403, Level = LogLevel.Warning, Message = "顯示系統匣圖示時擲出例外，視窗保持開啟。")]
    private partial void LogTrayFailed(Exception exception);

    [LoggerMessage(EventId = 4404, Level = LogLevel.Warning, Message = "隱藏視窗時擲出例外，視窗保持開啟。")]
    private partial void LogHideFailed(Exception exception);

    [LoggerMessage(EventId = 4405, Level = LogLevel.Warning, Message = "關閉前的非同步作業逾時，視窗重新顯示。")]
    private partial void LogShutdownTimedOut();

    [LoggerMessage(EventId = 4406, Level = LogLevel.Error, Message = "關閉前的非同步作業失敗，視窗重新顯示。")]
    private partial void LogShutdownFailed(Exception exception);

    [LoggerMessage(EventId = 4409, Level = LogLevel.Warning, Message = "恢復接受新作業時擲出例外，視窗仍會還原。")]
    private partial void LogResumeAcceptingFailed(Exception exception);

    [LoggerMessage(EventId = 4410, Level = LogLevel.Information, Message = "關閉前已停止接受新作業。")]
    private partial void LogStoppedAccepting();

    [LoggerMessage(EventId = 4411, Level = LogLevel.Information, Message = "關閉未完成，已恢復接受新作業。")]
    private partial void LogResumedAccepting();

    [LoggerMessage(EventId = 4407, Level = LogLevel.Warning, Message = "關閉作業失敗後還原視窗時擲出例外。")]
    private partial void LogRestoreFailed(Exception exception);

    [LoggerMessage(EventId = 4412, Level = LogLevel.Warning, Message = "工作階段即將結束，關閉前的非同步作業未在時限內完成，放行結束。")]
    private partial void LogSessionEndingTimedOut();

    [LoggerMessage(EventId = 4413, Level = LogLevel.Error, Message = "工作階段即將結束，關閉前的非同步作業失敗，放行結束。")]
    private partial void LogSessionEndingFailed(Exception exception);

    [LoggerMessage(EventId = 4416, Level = LogLevel.Information, Message = "工作階段沒有結束，重設關閉流程。")]
    private partial void LogSessionEndCancelled();

    // 一次關閉流程。SessionTimeout 為 null 時是視窗關閉啟動的流程，使用 ShutdownTimeout。
    private sealed class CloseFlow {
        public CloseFlow(TimeSpan? sessionTimeout) {
            SessionTimeout = sessionTimeout;
        }

        public TimeSpan? SessionTimeout { get; }

        public IBusyCoordinator? BusyCoordinator { get; set; }

        public bool HasSucceeded { get; set; }

        public bool HasFailed { get; set; }

        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
