using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Updates;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

[TestFixture]
public sealed class BusyCoordinatorUpdateApplyGateTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Test]
    public void GetAvailability_Idle_CanApply() {
        BusyCoordinatorUpdateApplyGate gate = new(new BusyCoordinator());

        UpdateApplyAvailability availability = gate.GetAvailability();

        using (Assert.EnterMultipleScope()) {
            Assert.That(availability.CanApply, Is.True);
            Assert.That(availability.Reason, Is.Null);
        }
    }

    [Test]
    public async Task GetAvailability_OperationRunning_CannotApplyWithBusyReasonAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        IOperationLease lease = await coordinator.BeginOperationAsync();

        UpdateApplyAvailability availability = gate.GetAvailability();
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(availability.CanApply, Is.False);
            Assert.That(availability.Reason, Is.EqualTo("作業進行中，請完成後再更新。"));
        }
    }

    [Test]
    public async Task GetAvailability_ExclusiveHeld_CannotApplyAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        IAsyncDisposable exclusive = await coordinator.AcquireExclusiveAsync();

        UpdateApplyAvailability availability = gate.GetAvailability();
        await exclusive.DisposeAsync();

        Assert.That(availability.CanApply, Is.False);
    }

    [Test]
    public void GetAvailability_CustomReasons_AreReturned() {
        FakeBusyCoordinator coordinator = new() { IsBusy = true };
        BusyCoordinatorUpdateApplyGate gate = new(
            coordinator,
            new BusyCoordinatorUpdateApplyGateOptions { BusyReason = "忙碌中", ClosingReason = "關閉中" }
        );

        UpdateApplyAvailability busy = gate.GetAvailability();
        coordinator.IsAccepting = false;
        UpdateApplyAvailability closing = gate.GetAvailability();

        using (Assert.EnterMultipleScope()) {
            Assert.That(busy.Reason, Is.EqualTo("忙碌中"));
            Assert.That(closing.Reason, Is.EqualTo("關閉中"));
        }
    }

    [Test]
    public void GetAvailability_StoppedAndIdle_CanApply() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        coordinator.StopAccepting();

        UpdateApplyAvailability availability = gate.GetAvailability();

        Assert.That(availability.CanApply, Is.True);
    }

    [Test]
    public async Task GetAvailability_StoppedAndBusy_ReturnsClosingReasonAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        IOperationLease lease = await coordinator.BeginOperationAsync();
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });

        UpdateApplyAvailability availability = gate.GetAvailability();
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(availability.CanApply, Is.False);
            Assert.That(availability.Reason, Is.EqualTo("應用程式正在關閉，無法套用更新。"));
        }
    }

    [Test]
    public async Task GetAvailability_CalledFromThreadPoolThread_DoesNotThrowAsync() {
        BusyCoordinatorUpdateApplyGate gate = new(new BusyCoordinator());

        UpdateApplyAvailability availability = await Task.Run(gate.GetAvailability).WaitAsync(Timeout);

        Assert.That(availability.CanApply, Is.True);
    }

    [Test]
    public async Task EnterAsync_Idle_GrantedAndLeaseHoldsExclusiveAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);

        UpdateApplyGateResult result = await gate.EnterAsync(CancellationToken.None);
        bool busyWhileHeld = coordinator.IsBusy;
        await result.Lease!.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsGranted, Is.True);
            Assert.That(busyWhileHeld, Is.True);
            Assert.That(coordinator.IsBusy, Is.False);
        }
    }

    [Test]
    public async Task EnterAsync_OperationRunning_WaitsUntilOperationEndsThenGrantedAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        IOperationLease operation = await coordinator.BeginOperationAsync();

        ValueTask<UpdateApplyGateResult> enter = gate.EnterAsync(CancellationToken.None);
        bool completedEarly = enter.IsCompleted;
        await operation.DisposeAsync();
        UpdateApplyGateResult result = await enter.AsTask().WaitAsync(Timeout);
        await result.Lease!.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(completedEarly, Is.False);
            Assert.That(result.IsGranted, Is.True);
        }
    }

    [Test]
    public async Task EnterAsync_WhileLeaseHeld_NewOperationWaitsUntilLeaseDisposedAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        UpdateApplyGateResult result = await gate.EnterAsync(CancellationToken.None);

        ValueTask<IOperationLease> newOperation = coordinator.BeginOperationAsync();
        bool startedWhileHeld = newOperation.IsCompleted;
        await result.Lease!.DisposeAsync();
        IOperationLease lease = await newOperation.AsTask().WaitAsync(Timeout);
        await lease.DisposeAsync();

        Assert.That(startedWhileHeld, Is.False);
    }

    [Test]
    public void AvailabilityChanged_FirstSubscriber_SubscribesToBusyChangedAndForwards() {
        FakeBusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        int raised = 0;

        gate.AvailabilityChanged += (_, _) => raised++;
        coordinator.RaiseBusyChanged();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.BusyChangedSubscriberCount, Is.EqualTo(1));
            Assert.That(raised, Is.EqualTo(1));
        }
    }

    [Test]
    public void AvailabilityChanged_LastSubscriberRemoved_UnsubscribesFromBusyChanged() {
        FakeBusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        EventHandler first = (_, _) => { };
        EventHandler second = (_, _) => { };

        gate.AvailabilityChanged += first;
        gate.AvailabilityChanged += second;
        gate.AvailabilityChanged -= first;
        int afterFirstRemoved = coordinator.BusyChangedSubscriberCount;
        gate.AvailabilityChanged -= second;

        using (Assert.EnterMultipleScope()) {
            Assert.That(afterFirstRemoved, Is.EqualTo(1));
            Assert.That(coordinator.BusyChangedSubscriberCount, Is.EqualTo(0));
        }
    }

    [Test]
    public void AvailabilityChanged_NoSubscribers_NeverSubscribesToCoordinator() {
        FakeBusyCoordinator coordinator = new();

        _ = new BusyCoordinatorUpdateApplyGate(coordinator);

        Assert.That(coordinator.BusyChangedSubscriberCount, Is.EqualTo(0));
    }

    [Test]
    public void AvailabilityChanged_SubscriberThrows_OtherSubscriberStillCalledAndWarningLogged() {
        FakeBusyCoordinator coordinator = new();
        ListLogger<BusyCoordinatorUpdateApplyGate> logger = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator, null, logger);
        int called = 0;
        gate.AvailabilityChanged += (_, _) => throw new InvalidOperationException("boom");
        gate.AvailabilityChanged += (_, _) => called++;

        coordinator.RaiseBusyChanged();

        using (Assert.EnterMultipleScope()) {
            Assert.That(called, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 3301), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task EnterAsync_CallerTokenAlreadyCancelled_ThrowsOperationCanceledExceptionAsync() {
        BusyCoordinatorUpdateApplyGate gate = new(new BusyCoordinator());
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await gate.EnterAsync(cancellation.Token));
    }

    [Test]
    public async Task EnterAsync_TokenCancelledWhileWaiting_ThrowsOperationCanceledExceptionAndDoesNotReturnDeniedAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        IOperationLease operation = await coordinator.BeginOperationAsync();
        using CancellationTokenSource cancellation = new();

        ValueTask<UpdateApplyGateResult> enter = gate.EnterAsync(cancellation.Token);
        await cancellation.CancelAsync();
        Task<UpdateApplyGateResult> task = enter.AsTask();
        await operation.DisposeAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await task.WaitAsync(Timeout));
    }

    [Test]
    public async Task EnterAsync_CoordinatorStopped_ReturnsDeniedAndDoesNotCallAcquireExclusiveAsync() {
        FakeBusyCoordinator coordinator = new() { IsAccepting = false };
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);

        UpdateApplyGateResult result = await gate.EnterAsync(CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsGranted, Is.False);
            Assert.That(result.DeniedReason, Is.EqualTo("應用程式正在關閉，無法套用更新。"));
            Assert.That(coordinator.ExclusiveCalls, Is.EqualTo(0));
        }
    }

    [Test]
    public async Task EnterAsync_StoppedWhileWaitingAndTokenNotCancelled_ReturnsDeniedAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        IOperationLease operation = await coordinator.BeginOperationAsync();

        ValueTask<UpdateApplyGateResult> enter = gate.EnterAsync(CancellationToken.None);
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });
        UpdateApplyGateResult result = await enter.AsTask().WaitAsync(Timeout);
        await operation.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsGranted, Is.False);
            Assert.That(result.DeniedReason, Is.EqualTo("應用程式正在關閉，無法套用更新。"));
        }
    }

    [Test]
    public async Task EnterAsync_AcquireThrowsOtherException_PropagatesAsync() {
        FakeBusyCoordinator coordinator = new() { OnAcquireExclusive = _ => throw new InvalidOperationException("boom") };
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await gate.EnterAsync(CancellationToken.None));
    }

    [Test]
    public async Task EnterAsync_StoppedAndTokenCancelledTogether_ThrowsOperationCanceledExceptionAsync() {
        using CancellationTokenSource cancellation = new();
        FakeBusyCoordinator coordinator = new() {
            OnAcquireExclusive = _ => {
                cancellation.Cancel();
                throw new OperationCanceledException();
            }
        };
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await gate.EnterAsync(cancellation.Token));
    }

    [Test]
    public void Constructor_NullCoordinator_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => new BusyCoordinatorUpdateApplyGate(null!));
    }

    [Test]
    public void GetAvailability_AfterRuntimeCultureSwitch_DefaultReasonsFollowLanguageAndAppReasonsStay() {
        FakeBusyCoordinator coordinator = new() { IsBusy = true };
        BusyCoordinatorUpdateApplyGate defaults = new(coordinator);
        BusyCoordinatorUpdateApplyGate custom = new(coordinator, new BusyCoordinatorUpdateApplyGateOptions { BusyReason = "忙碌中" });
        string? before = defaults.GetAvailability().Reason;

        DesktopKitLocalization.UICulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        string? after = defaults.GetAvailability().Reason;

        using (Assert.EnterMultipleScope()) {
            Assert.That(before, Is.EqualTo("作業進行中，請完成後再更新。"));
            Assert.That(after, Is.EqualTo(UpdateMessages.GateBusyReason));
            Assert.That(after, Is.Not.EqualTo(before));
            Assert.That(custom.GetAvailability().Reason, Is.EqualTo("忙碌中"));
        }
    }

    [TestCase("", "closing")]
    [TestCase("   ", "closing")]
    [TestCase("busy", "")]
    [TestCase("busy", "   ")]
    public void Constructor_BlankReason_ThrowsArgumentException(string busyReason, string closingReason) {
        BusyCoordinatorUpdateApplyGateOptions options = new() { BusyReason = busyReason, ClosingReason = closingReason };

        Assert.Throws<ArgumentException>(() => new BusyCoordinatorUpdateApplyGate(new FakeBusyCoordinator(), options));
    }

    [Test]
    public void Options_Default_DoesNotWaitForBusyOperations() {
        Assert.That(new BusyCoordinatorUpdateApplyGateOptions().WaitForBusyOperations, Is.False);
    }

    [Test]
    public async Task GetAvailability_WaitEnabledAndOperationRunning_CanApplyWithoutReasonAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator, WaitOptions());
        IOperationLease lease = await coordinator.BeginOperationAsync();

        UpdateApplyAvailability availability = gate.GetAvailability();
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(availability.CanApply, Is.True);
            Assert.That(availability.Reason, Is.Null);
        }
    }

    [Test]
    public async Task GetAvailability_WaitEnabledAndExclusiveHeld_CanApplyAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator, WaitOptions());
        IAsyncDisposable exclusive = await coordinator.AcquireExclusiveAsync();

        UpdateApplyAvailability availability = gate.GetAvailability();
        await exclusive.DisposeAsync();

        Assert.That(availability.CanApply, Is.True);
    }

    [Test]
    public async Task GetAvailability_WaitEnabledStoppedAndBusy_ReturnsClosingReasonAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator, WaitOptions());
        IOperationLease lease = await coordinator.BeginOperationAsync();
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });

        UpdateApplyAvailability busy = gate.GetAvailability();
        await lease.DisposeAsync();
        UpdateApplyAvailability idle = gate.GetAvailability();

        using (Assert.EnterMultipleScope()) {
            Assert.That(busy.CanApply, Is.False);
            Assert.That(busy.Reason, Is.EqualTo("應用程式正在關閉，無法套用更新。"));
            Assert.That(idle.CanApply, Is.True);
        }
    }

    [Test]
    public async Task AvailabilityChanged_StopAndResumeWhileBusy_RaisedForEachTransitionAsync() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator, WaitOptions());
        IOperationLease lease = await coordinator.BeginOperationAsync();
        List<bool> canApply = [];
        gate.AvailabilityChanged += (_, _) => canApply.Add(gate.GetAvailability().CanApply);

        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });
        coordinator.ResumeAccepting();
        List<bool> observed = [.. canApply];
        await lease.DisposeAsync();

        Assert.That(observed, Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void AvailabilityChanged_LastSubscriberRemoved_StopsForwardingAcceptingChanges() {
        BusyCoordinator coordinator = new();
        BusyCoordinatorUpdateApplyGate gate = new(coordinator);
        int raised = 0;
        EventHandler handler = (_, _) => raised++;

        gate.AvailabilityChanged += handler;
        coordinator.StopAccepting();
        gate.AvailabilityChanged -= handler;
        coordinator.ResumeAccepting();

        Assert.That(raised, Is.EqualTo(1));
    }

    private static BusyCoordinatorUpdateApplyGateOptions WaitOptions() {
        return new BusyCoordinatorUpdateApplyGateOptions { WaitForBusyOperations = true };
    }

    private sealed class FakeBusyCoordinator : IBusyCoordinator {
        private EventHandler? busyChanged;

        public int BusyChangedSubscriberCount => busyChanged?.GetInvocationList().Length ?? 0;

        public int ExclusiveCalls { get; private set; }

        public Func<CancellationToken, IAsyncDisposable>? OnAcquireExclusive { get; set; }

        public event EventHandler? BusyChanged {
            add => busyChanged += value;
            remove => busyChanged -= value;
        }

        public bool IsBusy { get; set; }

        public int ActiveOperationCount => IsBusy ? 1 : 0;

        public bool IsAccepting { get; set; } = true;

        public void RaiseBusyChanged() {
            busyChanged?.Invoke(this, EventArgs.Empty);
        }

        public ValueTask<IOperationLease> BeginOperationAsync(BusyOperationOptions? options = null, CancellationToken cancellationToken = default) {
            throw new NotSupportedException();
        }

        public ValueTask<IAsyncDisposable> AcquireExclusiveAsync(CancellationToken cancellationToken = default) {
            ExclusiveCalls++;
            IAsyncDisposable lease = OnAcquireExclusive?.Invoke(cancellationToken) ?? new NoopLease();
            return ValueTask.FromResult(lease);
        }

        public void StopAccepting(StopAcceptingOptions? options = null) {
            IsAccepting = false;
        }

        public void ResumeAccepting() {
            IsAccepting = true;
        }

        public Task WaitForIdleAsync(CancellationToken cancellationToken = default) {
            return Task.CompletedTask;
        }
    }

    private sealed class NoopLease : IAsyncDisposable {
        public ValueTask DisposeAsync() {
            return ValueTask.CompletedTask;
        }
    }
}
