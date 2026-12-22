using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 把 <see cref="IBusyCoordinator" /> 轉接為 <see cref="IUpdateApplyGate" />：有作業進行中時預設回報不可套用，套用期間持有協調器的獨佔租約。
/// </summary>
/// <remarks>
/// <para>
/// <see cref="GetAvailability" /> 預設只依 <see cref="IBusyCoordinator.IsBusy" /> 判定：
/// 關閉時套用在協調器停止接受並等到閒置之後才執行，此時必須回報可套用。
/// <see cref="BusyCoordinatorUpdateApplyGateOptions.WaitForBusyOperations" /> 為 <see langword="true" /> 時，
/// <see cref="IBusyCoordinator.IsAccepting" /> 為 <see langword="true" /> 期間即使忙碌也回報可套用。
/// </para>
/// <para>
/// 本類別只持有協調器的參考，延遲訂閱 <see cref="IBusyCoordinator.BusyChanged" />（第一個訂閱者出現時才訂閱，最後一個移除時取消），
/// 協調器另實作 <see cref="IAcceptingMonitor" /> 時一併訂閱 <see cref="IAcceptingMonitor.AcceptingChanged" />，
/// 因此不需要釋放。關閉時套用在服務容器釋放之後才使用本類別，這個設計使其不受容器釋放影響。
/// </para>
/// </remarks>
public sealed partial class BusyCoordinatorUpdateApplyGate : IUpdateApplyGate {
    private readonly IBusyCoordinator coordinator;
    private readonly string? busyReasonOverride;
    private readonly string? closingReasonOverride;
    private readonly bool waitForBusyOperations;
    private readonly ILogger logger;
    private readonly Lock sync = new();
    private EventHandler? availabilityChanged;
    private bool isSubscribed;

    /// <summary>
    /// 初始化 <see cref="BusyCoordinatorUpdateApplyGate" /> 類別的新執行個體。
    /// </summary>
    /// <param name="coordinator">忙碌狀態協調器。</param>
    /// <param name="options">忙碌等待與原因文字選項；未傳入時使用預設值。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentNullException"><paramref name="coordinator" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的原因文字為空白。</exception>
    public BusyCoordinatorUpdateApplyGate(
        IBusyCoordinator coordinator,
        BusyCoordinatorUpdateApplyGateOptions? options = null,
        ILogger<BusyCoordinatorUpdateApplyGate>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(coordinator);

        options ??= new BusyCoordinatorUpdateApplyGateOptions();
        if (options.BusyReason is not null) {
            ArgumentException.ThrowIfNullOrWhiteSpace(options.BusyReason, nameof(options));
        }

        if (options.ClosingReason is not null) {
            ArgumentException.ThrowIfNullOrWhiteSpace(options.ClosingReason, nameof(options));
        }

        this.coordinator = coordinator;
        busyReasonOverride = options.BusyReason;
        closingReasonOverride = options.ClosingReason;
        waitForBusyOperations = options.WaitForBusyOperations;
        this.logger = logger ?? NullLogger<BusyCoordinatorUpdateApplyGate>.Instance;
    }

    // 在產生原因的當下解析，App 未指定時使用目前 UI 語系的內建文字。
    private string BusyReason => busyReasonOverride ?? UpdateMessages.GateBusyReason;

    private string ClosingReason => closingReasonOverride ?? UpdateMessages.GateClosingReason;

    /// <inheritdoc />
    public event EventHandler? AvailabilityChanged {
        add {
            lock (sync) {
                availabilityChanged += value;
                if (!isSubscribed && availabilityChanged is not null) {
                    coordinator.BusyChanged += OnCoordinatorChanged;
                    if (coordinator is IAcceptingMonitor monitor) {
                        monitor.AcceptingChanged += OnCoordinatorChanged;
                    }

                    isSubscribed = true;
                }
            }
        }
        remove {
            lock (sync) {
                availabilityChanged -= value;
                if (isSubscribed && availabilityChanged is null) {
                    coordinator.BusyChanged -= OnCoordinatorChanged;
                    if (coordinator is IAcceptingMonitor monitor) {
                        monitor.AcceptingChanged -= OnCoordinatorChanged;
                    }

                    isSubscribed = false;
                }
            }
        }
    }

    /// <inheritdoc />
    public UpdateApplyAvailability GetAvailability() {
        if (!coordinator.IsBusy || (waitForBusyOperations && coordinator.IsAccepting)) {
            return new UpdateApplyAvailability { CanApply = true };
        }

        return new UpdateApplyAvailability {
            CanApply = false,
            Reason = coordinator.IsAccepting ? BusyReason : ClosingReason
        };
    }

    /// <inheritdoc />
    /// <remarks>
    /// 協調器已停止接受作業時回傳拒絕。取得獨佔租約的等待被取消時，只有在呼叫端的權杖未被取消（即協調器因停止而喚醒等待者）
    /// 才轉為拒絕；呼叫端權杖或逾時造成的取消原樣擲出，讓 <see cref="UpdateService" /> 區分取消與逾時。
    /// </remarks>
    public async ValueTask<UpdateApplyGateResult> EnterAsync(CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();

        if (!coordinator.IsAccepting) {
            LogDeniedClosing();
            return UpdateApplyGateResult.Denied(ClosingReason);
        }

        try {
            IAsyncDisposable lease = await coordinator.AcquireExclusiveAsync(cancellationToken).ConfigureAwait(false);
            return UpdateApplyGateResult.Granted(lease);
        } catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) {
            LogDeniedClosing();
            return UpdateApplyGateResult.Denied(ClosingReason);
        }
    }

    private void OnCoordinatorChanged(object? sender, EventArgs e) {
        EventHandler? handlers;
        lock (sync) {
            handlers = availabilityChanged;
        }

        if (handlers is null) {
            return;
        }

        foreach (Delegate handler in handlers.GetInvocationList()) {
            try {
                ((EventHandler)handler)(this, EventArgs.Empty);
            } catch (Exception exception) {
                LogAvailabilityHandlerFailed(exception);
            }
        }
    }

    [LoggerMessage(EventId = 3301, Level = LogLevel.Warning, Message = "AvailabilityChanged 事件的處理常式擲出例外，已略過。")]
    private partial void LogAvailabilityHandlerFailed(Exception exception);

    [LoggerMessage(EventId = 3302, Level = LogLevel.Information, Message = "應用程式已停止接受新的作業，拒絕套用更新。")]
    private partial void LogDeniedClosing();
}
