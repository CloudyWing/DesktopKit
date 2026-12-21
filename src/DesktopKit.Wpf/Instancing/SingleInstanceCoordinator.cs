using System.Diagnostics;
using System.Globalization;
using System.Security.Principal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 協調同一使用者同一工作階段只允許一個執行個體。第二個執行個體會通知既有的執行個體後結束。
/// </summary>
/// <remarks>
/// <see cref="Create" /> 與 <see cref="Dispose" /> 必須在同一個執行緒呼叫，因為 Mutex 只能由擁有它的執行緒釋放，
/// 例如 STA 的 <c>Main</c>，或 <c>OnStartup</c> 與 <c>OnExit</c> 所在的 UI 執行緒。
/// 第二個執行個體可以透過 <see cref="SingleInstanceOptions.ActivationArguments" /> 傳遞命令列參數，
/// 主要執行個體以 <see cref="ActivationRequested" /> 事件收到。
/// </remarks>
public sealed partial class SingleInstanceCoordinator : IDisposable {
    private readonly ISingleInstanceLock? instanceLock;
    private readonly ActivationPipeServer? server;
    private readonly PendingActivationRelay relay;
    private readonly ILogger logger;
    private readonly Lock subscriptionGate = new();
    private readonly Lock subscriberGate = new();
    private EventHandler<ActivationRequestedEventArgs>? activationRequested;
    private EventHandler<ActivationRequestedEventArgs>? legacyAdapter;
    private bool isRelayAttached;
    private int isDisposed;

    private SingleInstanceCoordinator(
        SingleInstanceOutcome outcome,
        string timedOutMessage,
        ISingleInstanceLock? instanceLock,
        ActivationPipeServer? server,
        PendingActivationRelay relay,
        ILogger logger
    ) {
        Outcome = outcome;
        TimedOutMessage = timedOutMessage;
        this.instanceLock = instanceLock;
        this.server = server;
        this.relay = relay;
        this.logger = logger;
    }

    /// <summary>
    /// 在主要執行個體收到第二個執行個體的啟用要求時發生。
    /// </summary>
    /// <remarks>
    /// 即時到達的要求在通知管道的背景執行緒上觸發；第一個訂閱者出現時，先前累積的要求（最多 16 筆，
    /// 相鄰且沒有參數的要求合併為一筆）依序在訂閱的執行緒上補送，通常是 UI 執行緒。
    /// 處理常式需要操作視窗時，一律自行切回 UI 執行緒，例如 <c>Dispatcher.BeginInvoke</c>，不應同步等待 UI 執行緒
    /// （例如 <c>Dispatcher.Invoke</c>），否則 UI 執行緒同時釋放協調者時，釋放只會等待有限時間後放棄。
    /// <para>
    /// 處理常式在回覆第二個執行個體之前執行，必須只做轉送並立即返回。阻塞超過
    /// <see cref="SingleInstanceOptions.AttemptTimeout" /> 時，第二個執行個體會重送，同一組參數可能被送達兩次。
    /// </para>
    /// <para>
    /// 參數是同一使用者的其他處理序也可以送出的輸入，屬不受信任的輸入，使用前必須驗證，套件不會執行或解讀參數。
    /// 任一訂閱者擲出例外只會寫入記錄，不影響其他訂閱者。
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">目前的程序不是主要執行個體。</exception>
    public event EventHandler<ActivationRequestedEventArgs>? ActivationRequested {
        add {
            if (value is null) {
                return;
            }

            ThrowIfNotPrimary();
            bool needsReplay;
            lock (subscriptionGate) {
                needsReplay = SwapSubscribers(value, null);
            }

            // 補送會呼叫訂閱者，必須在 subscriptionGate 之外執行，否則訂閱者取得自己的鎖並等待其他增減訂閱的執行緒時會死結。
            if (needsReplay) {
                relay.Replay();
            }
        }
        remove {
            if (value is null) {
                return;
            }

            lock (subscriptionGate) {
                SwapSubscribers(null, value);
            }
        }
    }

    /// <summary>
    /// 取得協商的結果。
    /// </summary>
    public SingleInstanceOutcome Outcome { get; }

    /// <summary>
    /// 取得 <see cref="SingleInstanceOutcome.TimedOut" /> 時要顯示給使用者的提示文字。
    /// </summary>
    public string TimedOutMessage { get; }

    /// <summary>
    /// 協商並建立協調者。
    /// </summary>
    /// <remarks>
    /// <see cref="SingleInstanceOutcome.SignaledPrimary" /> 時 App 應立即結束；
    /// <see cref="SingleInstanceOutcome.TimedOut" /> 時顯示 <see cref="TimedOutMessage" /> 後結束。
    /// 主要執行個體的通知管道建立失敗時只寫入記錄，App 照常執行但沒有喚醒能力。
    /// </remarks>
    /// <param name="options">單一執行個體選項。</param>
    /// <param name="logger">記錄器。</param>
    /// <returns>協調者。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="options" /> 的 <see cref="SingleInstanceOptions.AppId" /> 為空白或含不允許的字元，
    /// <see cref="SingleInstanceOptions.MutexNameFormat" />、<see cref="SingleInstanceOptions.PipeNameFormat" /> 不合法，
    /// 或 <see cref="SingleInstanceOptions.ActivationArguments" /> 含 <see langword="null" /> 元素。
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options" /> 的時間設定不大於零，或超過上限；<see cref="SingleInstanceOptions.NegotiationTimeout" /> 與 <see cref="SingleInstanceOptions.AttemptTimeout" /> 上限約 49.7 天，<see cref="SingleInstanceOptions.RetryInterval" /> 上限約 24.8 天。</exception>
    /// <exception cref="InvalidOperationException">無法取得目前 Windows 使用者的 SID。</exception>
    public static SingleInstanceCoordinator Create(
        SingleInstanceOptions options,
        ILogger<SingleInstanceCoordinator>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(options);
        SingleInstanceNames.ValidateAppId(options.AppId);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.NegotiationTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.NegotiationTimeout, TimerLimits.Max);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.AttemptTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.AttemptTimeout, TimerLimits.Max);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.RetryInterval, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.RetryInterval, TimerLimits.SleepMax);
        ActivationRequest activationRequest = ActivationArguments.Limit(options.ActivationArguments);

        ILogger effectiveLogger = logger ?? NullLogger<SingleInstanceCoordinator>.Instance;
        string displayName = string.IsNullOrWhiteSpace(options.DisplayName) ? options.AppId : options.DisplayName;
        string timedOutMessage = string.Format(CultureInfo.CurrentCulture, WpfTexts.SingleInstanceTimedOutFormat, displayName);
        SingleInstanceNames names = SingleInstanceNames.Create(
            options.AppId,
            GetCurrentUserSid(),
            GetSessionId(),
            options.MutexNameFormat,
            options.PipeNameFormat
        );

        NegotiationResult result = SingleInstanceNegotiator.Negotiate(
            () => NamedMutexLock.TryCreate(names.MutexName),
            timeout => ActivationPipeClient.TrySend(names.PipeName, options.AppId, timeout, null, activationRequest),
            Thread.Sleep,
            options.NegotiationTimeout,
            options.AttemptTimeout,
            options.RetryInterval,
            TimeProvider.System
        );

        PendingActivationRelay relay = new();
        switch (result.Outcome) {
            case SingleInstanceOutcome.SignaledPrimary:
                // 讓主要執行個體在收到通知後有權限取得前景。
                ForegroundPermission.Allow(result.ServerProcessId);
                if (activationRequest.IsTruncated) {
                    LogArgumentsTruncated(
                        effectiveLogger,
                        options.ActivationArguments?.Count ?? 0,
                        activationRequest.Arguments.Count
                    );
                }

                return new SingleInstanceCoordinator(result.Outcome, timedOutMessage, null, null, relay, effectiveLogger);
            case SingleInstanceOutcome.TimedOut:
                return new SingleInstanceCoordinator(result.Outcome, timedOutMessage, null, null, relay, effectiveLogger);
            default:
                SingleInstanceCoordinator coordinator = new(
                    result.Outcome,
                    timedOutMessage,
                    result.InstanceLock,
                    CreateServer(names.PipeName, options.AppId, relay, effectiveLogger),
                    relay,
                    effectiveLogger
                );
                return coordinator;
        }
    }

    /// <summary>
    /// 設定收到啟用要求時的處理常式，不需要命令列參數時使用。已經有等待中的啟用要求時，立即補送。
    /// </summary>
    /// <remarks>
    /// 重複呼叫時取代前一次設定的處理常式，與 <see cref="ActivationRequested" /> 可以同時使用。
    /// 執行緒與處理常式的限制同 <see cref="ActivationRequested" />：處理常式在通知管道的背景執行緒上被呼叫，
    /// 需要操作視窗時，由呼叫端自行切回 UI 執行緒，例如 <c>Dispatcher.BeginInvoke</c>，並且必須立即返回。
    /// </remarks>
    /// <param name="handler">處理常式。</param>
    /// <exception cref="ArgumentNullException"><paramref name="handler" /> 為 <see langword="null" />。</exception>
    /// <exception cref="InvalidOperationException">目前的程序不是主要執行個體。</exception>
    public void SetActivationHandler(Action handler) {
        ArgumentNullException.ThrowIfNull(handler);
        ThrowIfNotPrimary();

        // 在同一個臨界區內一次移除舊的轉接並加入新的，替換過程中不會有要求同時送給新舊兩個處理常式，
        // 也不會因為舊的先被移除而使接收端被卸除。
        EventHandler<ActivationRequestedEventArgs> adapter = (_, _) => handler();
        bool needsReplay;
        lock (subscriptionGate) {
            EventHandler<ActivationRequestedEventArgs>? previous = legacyAdapter;
            legacyAdapter = adapter;
            needsReplay = SwapSubscribers(adapter, previous);
        }

        if (needsReplay) {
            relay.Replay();
        }
    }

    /// <summary>
    /// 停止接收通知並釋放鎖。必須在呼叫 <see cref="Create" /> 的同一個執行緒呼叫，可重複呼叫。
    /// </summary>
    public void Dispose() {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0) {
            return;
        }

        try {
            server?.Dispose();
        } finally {
            // 管道伺服器釋放失敗時仍要釋放鎖，否則同一處理序的後續啟動會一直被判為第二個執行個體。
            instanceLock?.Dispose();
        }
    }

    private static ActivationPipeServer? CreateServer(
        string pipeName,
        string appId,
        PendingActivationRelay relay,
        ILogger logger
    ) {
        ActivationPipeServer server = new(pipeName, appId, request => DispatchActivation(relay, request, logger), logger);
        try {
            server.Start();
            return server;
        } catch (Exception exception) {
            // 通知管道建立失敗時 App 照常執行，只是沒有喚醒既有視窗的能力。
            LogPipeServerFailed(logger, exception);
            server.Dispose();
            return null;
        }
    }

    private static void DispatchActivation(PendingActivationRelay relay, ActivationRequest request, ILogger logger) {
        try {
            if (relay.Request(request) == RelayDisposition.QueuedAndDroppedOldest) {
                LogRelayQueueFull(logger);
            }
        } catch (Exception exception) {
            // 要求已被接受，處理常式的失敗不應讓第二個執行個體誤判為沒有回應。
            LogActivationHandlerFailed(logger, exception);
        }
    }

    private static string GetCurrentUserSid() {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return identity.User?.Value
            ?? throw new InvalidOperationException("無法取得目前 Windows 使用者的 SID。");
    }

    private static int GetSessionId() {
        using Process process = Process.GetCurrentProcess();
        return process.SessionId;
    }

    // 呼叫端必須持有 subscriptionGate：增減訂閱與附掛、卸除接收端必須是同一個序列化的步驟，
    // 否則併發的訂閱與取消訂閱可能使接收端的附掛狀態與訂閱者清單不一致。subscriberGate 只保護委派欄位本身。
    // 回傳 true 時有等待中的要求需要補送，呼叫端必須在釋放 subscriptionGate 之後呼叫 relay.Replay()。
    private bool SwapSubscribers(
        EventHandler<ActivationRequestedEventArgs>? added,
        EventHandler<ActivationRequestedEventArgs>? removed
    ) {
        bool shouldAttach = false;
        bool shouldDetach = false;
        lock (subscriberGate) {
            if (removed is not null) {
                activationRequested -= removed;
            }

            if (added is not null) {
                activationRequested += added;
            }

            if (activationRequested is not null && !isRelayAttached) {
                isRelayAttached = true;
                shouldAttach = true;
            } else if (activationRequested is null && isRelayAttached) {
                isRelayAttached = false;
                shouldDetach = true;
            }
        }

        if (shouldAttach) {
            return relay.BeginAttach(RaiseActivationRequested);
        }

        if (shouldDetach) {
            relay.Detach();
        }

        return false;
    }

    private void ThrowIfNotPrimary() {
        if (Outcome != SingleInstanceOutcome.Primary) {
            throw new InvalidOperationException("只有主要執行個體可以設定啟用處理常式。");
        }
    }

    private void RaiseActivationRequested(ActivationRequest request) {
        EventHandler<ActivationRequestedEventArgs>? handlers;
        lock (subscriberGate) {
            handlers = activationRequested;
        }

        if (handlers is null) {
            return;
        }

        ActivationRequestedEventArgs args = new(request.Arguments, request.IsTruncated);
        foreach (EventHandler<ActivationRequestedEventArgs> subscriber in handlers.GetInvocationList()) {
            try {
                subscriber(this, args);
            } catch (Exception exception) {
                LogActivationHandlerFailed(logger, exception);
            }
        }
    }

    [LoggerMessage(EventId = 4202, Level = LogLevel.Warning, Message = "無法建立啟用通知管道，應用程式仍會執行，但無法被第二個執行個體喚醒。")]
    private static partial void LogPipeServerFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4203, Level = LogLevel.Warning, Message = "啟用處理常式擲出例外。")]
    private static partial void LogActivationHandlerFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4205, Level = LogLevel.Warning, Message = "送出的啟動參數超過上限而被截斷，原有 {OriginalCount} 個參數，保留 {KeptCount} 個。")]
    private static partial void LogArgumentsTruncated(ILogger logger, int originalCount, int keptCount);

    [LoggerMessage(EventId = 4208, Level = LogLevel.Warning, Message = "尚未有訂閱者的啟用要求已達佇列上限，已丟棄最舊的一筆。")]
    private static partial void LogRelayQueueFull(ILogger logger);
}
