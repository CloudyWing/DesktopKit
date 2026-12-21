using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Updates;

namespace CloudyWing.DesktopKit.Sample.Simulation;

/// <summary>
/// 套用閘門的模擬模式。
/// </summary>
public enum GateMode {
    /// <summary>
    /// 允許套用。
    /// </summary>
    Allow,

    /// <summary>
    /// 立即拒絕並提供原因。
    /// </summary>
    DenyImmediately,

    /// <summary>
    /// 等待指定秒數後允許。
    /// </summary>
    WaitThenAllow,

    /// <summary>
    /// 依忙碌協調器判定，委派給 <see cref="BusyCoordinatorUpdateApplyGate" />。
    /// </summary>
    Coordinator
}

/// <summary>
/// 示範「立即判斷並給原因」與「可等待」兩種形式的套用閘門，以及委派給 <see cref="BusyCoordinatorUpdateApplyGate" /> 的忙碌協調器模式。
/// </summary>
public sealed class SampleApplyGate : IUpdateApplyGate {
    private readonly BusyCoordinatorUpdateApplyGate coordinatorGate;
    private volatile GateMode mode = GateMode.Allow;

    /// <summary>
    /// 初始化 <see cref="SampleApplyGate" /> 類別的新執行個體。
    /// </summary>
    /// <param name="busyCoordinator">忙碌狀態協調器，忙碌協調器模式依它判定。</param>
    public SampleApplyGate(IBusyCoordinator busyCoordinator) {
        coordinatorGate = new BusyCoordinatorUpdateApplyGate(busyCoordinator);
        coordinatorGate.AvailabilityChanged += (_, _) => {
            if (mode == GateMode.Coordinator) {
                AvailabilityChanged?.Invoke(this, EventArgs.Empty);
            }
        };
    }

    /// <summary>
    /// 立即拒絕時顯示的原因。
    /// </summary>
    public const string DenyReason = "目前有進行中的作業（模擬），請稍後再試。";

    /// <inheritdoc />
    public event EventHandler? AvailabilityChanged;

    /// <summary>
    /// 取得或設定模擬模式，變更時通知可套用狀態改變。
    /// </summary>
    public GateMode Mode {
        get => mode;
        set {
            mode = value;
            AvailabilityChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 取得或設定「等待後允許」模式的等待秒數。
    /// </summary>
    public int WaitSeconds { get; set; } = 3;

    /// <inheritdoc />
    public UpdateApplyAvailability GetAvailability() {
        if (mode == GateMode.Coordinator) {
            return coordinatorGate.GetAvailability();
        }

        return mode == GateMode.DenyImmediately
            ? new UpdateApplyAvailability { CanApply = false, Reason = DenyReason }
            : new UpdateApplyAvailability { CanApply = true };
    }

    /// <inheritdoc />
    public async ValueTask<UpdateApplyGateResult> EnterAsync(CancellationToken cancellationToken) {
        switch (mode) {
            case GateMode.Coordinator:
                return await coordinatorGate.EnterAsync(cancellationToken);
            case GateMode.DenyImmediately:
                return UpdateApplyGateResult.Denied(DenyReason);
            case GateMode.WaitThenAllow:
                await Task.Delay(TimeSpan.FromSeconds(WaitSeconds), cancellationToken);
                return UpdateApplyGateResult.Granted();
            default:
                return UpdateApplyGateResult.Granted();
        }
    }
}
