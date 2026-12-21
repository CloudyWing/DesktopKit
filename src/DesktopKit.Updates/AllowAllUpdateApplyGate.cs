namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 預設的套用閘門，永遠允許套用。
/// </summary>
internal sealed class AllowAllUpdateApplyGate : IUpdateApplyGate {
    public event EventHandler? AvailabilityChanged {
        add { }
        remove { }
    }

    public UpdateApplyAvailability GetAvailability() {
        return new UpdateApplyAvailability { CanApply = true };
    }

    public ValueTask<UpdateApplyGateResult> EnterAsync(CancellationToken cancellationToken) {
        return ValueTask.FromResult(UpdateApplyGateResult.Granted());
    }
}
