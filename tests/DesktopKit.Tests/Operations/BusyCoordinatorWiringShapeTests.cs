using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Updates;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

/// <summary>
/// 以測試專用的轉接類別確認 <see cref="IBusyCoordinator" /> 的形狀足以接上更新閘門、WebView 重建延後與關閉前等待三個接點。
/// </summary>
[TestFixture]
public sealed class BusyCoordinatorWiringShapeTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [TestCase(false)]
    [TestCase(true)]
    public void GetAvailability_IdleAndBusy_ReflectsIsBusy(bool useFake) {
        (IBusyCoordinator coordinator, FakeBusyCoordinator? fake) = Create(useFake);
        CoordinatorUpdateApplyGate gate = new(coordinator);

        UpdateApplyAvailability idle = gate.GetAvailability();
        IAsyncDisposable? busyLease = MakeBusy(coordinator, fake);
        UpdateApplyAvailability busy = gate.GetAvailability();

        using (Assert.EnterMultipleScope()) {
            Assert.That(idle.CanApply, Is.True);
            Assert.That(busy.CanApply, Is.False);
            Assert.That(busy.Reason, Is.Not.Null.And.Not.Empty);
        }

        busyLease?.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AvailabilityChanged_BusyChanged_IsForwarded(bool useFake) {
        (IBusyCoordinator coordinator, FakeBusyCoordinator? fake) = Create(useFake);
        CoordinatorUpdateApplyGate gate = new(coordinator);
        int raised = 0;
        gate.AvailabilityChanged += (_, _) => raised++;

        IAsyncDisposable? lease = MakeBusy(coordinator, fake);
        lease?.DisposeAsync().AsTask().GetAwaiter().GetResult();

        Assert.That(raised, Is.EqualTo(2));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task EnterAsync_Idle_GrantsAndReleaseMakesCoordinatorIdleAsync(bool useFake) {
        (IBusyCoordinator coordinator, _) = Create(useFake);
        CoordinatorUpdateApplyGate gate = new(coordinator);

        UpdateApplyGateResult result = await gate.EnterAsync(CancellationToken.None);
        bool busyWhileGranted = coordinator.IsBusy;
        if (result.Lease is not null) {
            await result.Lease.DisposeAsync();
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsGranted, Is.True);
            Assert.That(busyWhileGranted, Is.True);
            Assert.That(coordinator.IsBusy, Is.False);
        }
    }

    [Test]
    public async Task EnterAsync_Busy_WaitsForOperationsThenGrantsAsync() {
        BusyCoordinator coordinator = new();
        CoordinatorUpdateApplyGate gate = new(coordinator);
        IOperationLease operation = await coordinator.BeginOperationAsync();

        ValueTask<UpdateApplyGateResult> enter = gate.EnterAsync(CancellationToken.None);
        bool waiting = !enter.IsCompleted;
        await operation.DisposeAsync();
        UpdateApplyGateResult result = await enter.AsTask().WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(waiting, Is.True);
            Assert.That(result.IsGranted, Is.True);
        }

        await result.Lease!.DisposeAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task EnterAsync_CanceledToken_ReturnsDeniedInsteadOfThrowingAsync(bool useFake) {
        (IBusyCoordinator coordinator, FakeBusyCoordinator? fake) = Create(useFake);
        CoordinatorUpdateApplyGate gate = new(coordinator);
        IAsyncDisposable? busyLease = MakeBusy(coordinator, fake);
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        UpdateApplyGateResult result = await gate.EnterAsync(cancellation.Token);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsGranted, Is.False);
            Assert.That(result.DeniedReason, Is.Not.Null.And.Not.Empty);
        }

        if (busyLease is not null) {
            await busyLease.DisposeAsync();
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task EnterAsync_CoordinatorStopped_ReturnsDeniedWithoutAcquiringAsync(bool useFake) {
        (IBusyCoordinator coordinator, FakeBusyCoordinator? fake) = Create(useFake);
        CoordinatorUpdateApplyGate gate = new(coordinator);
        coordinator.StopAccepting();

        UpdateApplyGateResult result = await gate.EnterAsync(CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsGranted, Is.False);
            Assert.That(result.DeniedReason, Is.Not.Null.And.Not.Empty);
            Assert.That(coordinator.IsBusy, Is.False);
            if (fake is not null) {
                Assert.That(fake.ExclusiveCalls, Is.Zero);
            }
        }
    }

    [Test]
    public async Task GetAvailability_AfterStopAndDrain_AllowsApplyOnExitAsync() {
        BusyCoordinator coordinator = new();
        CoordinatorUpdateApplyGate gate = new(coordinator);
        IOperationLease operation = await coordinator.BeginOperationAsync();
        coordinator.StopAccepting();
        UpdateApplyAvailability whileDraining = gate.GetAvailability();

        await operation.DisposeAsync();
        UpdateApplyAvailability afterDrain = gate.GetAvailability();

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileDraining.CanApply, Is.False);
            Assert.That(afterDrain.CanApply, Is.True);
        }
    }

    [Test]
    public async Task IsBusyFunc_ReadFromManyThreadPoolThreads_DoesNotThrowAsync() {
        BusyCoordinator coordinator = new();
        Func<bool> isBusy = () => coordinator.IsBusy;
        using CancellationTokenSource stop = new();

        Task churn = Task.Run(async () => {
            while (!stop.IsCancellationRequested) {
                await using IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
                await Task.Yield();
            }
        });

        int reads = 0;
        Task[] readers = [.. Enumerable.Range(0, 8).Select(_ => Task.Run(() => {
            for (int i = 0; i < 2000; i++) {
                isBusy();
                Interlocked.Increment(ref reads);
            }
        }))];

        await Assert.DoesNotThrowAsync(async () => await Task.WhenAll(readers).WaitAsync(Timeout));
        Assert.That(reads, Is.EqualTo(16000));
        await stop.CancelAsync();
        await churn.WaitAsync(Timeout);
    }

    [Test]
    public async Task ShutdownFunc_WithOperation_CompletesAfterOperationReleasedAsync() {
        BusyCoordinator coordinator = new();
        Func<CancellationToken, Task> shutdown = Shutdown(coordinator);
        IOperationLease operation = await coordinator.BeginOperationAsync();

        Task shutdownTask = shutdown(CancellationToken.None);
        bool completedEarly = shutdownTask.IsCompleted;
        bool rejectsNewWork = !coordinator.IsAccepting;
        await operation.DisposeAsync();
        await shutdownTask.WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(completedEarly, Is.False);
            Assert.That(rejectsNewWork, Is.True);
        }
    }

    [Test]
    public async Task ShutdownFunc_TimeoutThenResume_AcceptsNewOperationsAgainAsync() {
        BusyCoordinator coordinator = new();
        Func<CancellationToken, Task> shutdown = Shutdown(coordinator);
        IOperationLease operation = await coordinator.BeginOperationAsync();
        using CancellationTokenSource timeout = new();
        await timeout.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await shutdown(timeout.Token));
        bool stoppedAfterFailure = !coordinator.IsAccepting;
        coordinator.ResumeAccepting();
        IOperationLease retry = await coordinator.BeginOperationAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(stoppedAfterFailure, Is.True);
            Assert.That(coordinator.IsAccepting, Is.True);
            Assert.That(retry.CancellationToken.IsCancellationRequested, Is.False);
        }

        await retry.DisposeAsync();
        await operation.DisposeAsync();
    }

    private static Func<CancellationToken, Task> Shutdown(IBusyCoordinator coordinator) {
        return ct => {
            coordinator.StopAccepting();
            return coordinator.WaitForIdleAsync(ct);
        };
    }

    private static (IBusyCoordinator Coordinator, FakeBusyCoordinator? Fake) Create(bool useFake) {
        if (useFake) {
            FakeBusyCoordinator fake = new();
            return (fake, fake);
        }

        return (new BusyCoordinator(), null);
    }

    private static IAsyncDisposable? MakeBusy(IBusyCoordinator coordinator, FakeBusyCoordinator? fake) {
        if (fake is not null) {
            fake.SetBusy(true);
            return new FakeLease(() => fake.SetBusy(false));
        }

        return coordinator.BeginOperationAsync().AsTask().GetAwaiter().GetResult();
    }

    private sealed class CoordinatorUpdateApplyGate : IUpdateApplyGate {
        private readonly IBusyCoordinator coordinator;

        public CoordinatorUpdateApplyGate(IBusyCoordinator coordinator) {
            this.coordinator = coordinator;
            coordinator.BusyChanged += (_, _) => AvailabilityChanged?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler? AvailabilityChanged;

        public UpdateApplyAvailability GetAvailability() {
            return coordinator.IsBusy
                ? new UpdateApplyAvailability { CanApply = false, Reason = "仍有作業進行中。" }
                : new UpdateApplyAvailability { CanApply = true };
        }

        public async ValueTask<UpdateApplyGateResult> EnterAsync(CancellationToken cancellationToken) {
            if (!coordinator.IsAccepting) {
                return UpdateApplyGateResult.Denied("應用程式正在關閉。");
            }

            try {
                IAsyncDisposable lease = await coordinator.AcquireExclusiveAsync(cancellationToken).ConfigureAwait(false);
                return UpdateApplyGateResult.Granted(lease);
            } catch (OperationCanceledException) {
                return UpdateApplyGateResult.Denied("等待作業結束已取消或逾時。");
            }
        }
    }

    private sealed class FakeBusyCoordinator : IBusyCoordinator {
        private bool isBusy;

        public bool IsBusy => Volatile.Read(ref isBusy);

        public int ActiveOperationCount => IsBusy ? 1 : 0;

        public bool IsAccepting { get; private set; } = true;

        public int ExclusiveCalls { get; private set; }

        public event EventHandler? BusyChanged;

        public void SetBusy(bool value) {
            Volatile.Write(ref isBusy, value);
            BusyChanged?.Invoke(this, EventArgs.Empty);
        }

        public ValueTask<IOperationLease> BeginOperationAsync(BusyOperationOptions? options = null, CancellationToken cancellationToken = default) {
            throw new NotSupportedException();
        }

        public ValueTask<IAsyncDisposable> AcquireExclusiveAsync(CancellationToken cancellationToken = default) {
            ExclusiveCalls++;
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsAccepting) {
                throw new OperationCanceledException();
            }

            SetBusy(true);
            return ValueTask.FromResult<IAsyncDisposable>(new FakeLease(() => SetBusy(false)));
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

    private sealed class FakeLease : IAsyncDisposable {
        private readonly Action release;

        public FakeLease(Action release) {
            this.release = release;
        }

        public ValueTask DisposeAsync() {
            release();
            return ValueTask.CompletedTask;
        }
    }
}
