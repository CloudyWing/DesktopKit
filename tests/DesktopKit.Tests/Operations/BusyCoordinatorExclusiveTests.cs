using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyCoordinatorExclusiveTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Test]
    public async Task AcquireExclusiveAsync_NoOperations_AcquiresImmediatelyAndMarksBusyAsync() {
        BusyCoordinator coordinator = new();

        ValueTask<IAsyncDisposable> acquire = coordinator.AcquireExclusiveAsync();
        bool immediate = acquire.IsCompletedSuccessfully;
        IAsyncDisposable lease = await acquire;
        bool busyWhileHeld = coordinator.IsBusy;
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(immediate, Is.True);
            Assert.That(busyWhileHeld, Is.True);
            Assert.That(coordinator.IsBusy, Is.False);
        }
    }

    [Test]
    public async Task AcquireExclusiveAsync_WithOperation_WaitsForReleaseAndBlocksNewOperationsAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease operation = await coordinator.BeginOperationAsync();

        ValueTask<IAsyncDisposable> exclusiveTask = coordinator.AcquireExclusiveAsync();
        bool exclusiveWaiting = !exclusiveTask.IsCompleted;
        ValueTask<IOperationLease> newOperationTask = coordinator.BeginOperationAsync();
        bool newOperationBlocked = !newOperationTask.IsCompleted;
        bool busyWhileDraining = coordinator.IsBusy;

        await operation.DisposeAsync();
        IAsyncDisposable exclusive = await exclusiveTask.AsTask().WaitAsync(Timeout);
        bool stillBlockedWhileHeld = !newOperationTask.IsCompleted;
        await exclusive.DisposeAsync();
        IOperationLease newOperation = await newOperationTask.AsTask().WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(exclusiveWaiting, Is.True);
            Assert.That(newOperationBlocked, Is.True);
            Assert.That(busyWhileDraining, Is.True);
            Assert.That(stillBlockedWhileHeld, Is.True);
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(1));
        }

        await newOperation.DisposeAsync();
    }

    [Test]
    public async Task AcquireExclusiveAsync_QueuedSameKeyOperation_IsDrainedWithoutDeadlockAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease first = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        ValueTask<IOperationLease> secondTask = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        ValueTask<IAsyncDisposable> exclusiveTask = coordinator.AcquireExclusiveAsync();

        await first.DisposeAsync();
        IOperationLease second = await secondTask.AsTask().WaitAsync(Timeout);
        bool exclusiveWaitingForSecond = !exclusiveTask.IsCompleted;
        await second.DisposeAsync();
        IAsyncDisposable exclusive = await exclusiveTask.AsTask().WaitAsync(Timeout);

        Assert.That(exclusiveWaitingForSecond, Is.True);
        await exclusive.DisposeAsync();
    }

    [Test]
    public async Task AcquireExclusiveAsync_SecondExclusive_WaitsForFirstReleaseAsync() {
        BusyCoordinator coordinator = new();
        IAsyncDisposable first = await coordinator.AcquireExclusiveAsync();

        ValueTask<IAsyncDisposable> secondTask = coordinator.AcquireExclusiveAsync();
        bool waiting = !secondTask.IsCompleted;
        await first.DisposeAsync();
        IAsyncDisposable second = await secondTask.AsTask().WaitAsync(Timeout);

        Assert.That(waiting, Is.True);
        await second.DisposeAsync();
        Assert.That(coordinator.IsBusy, Is.False);
    }

    [Test]
    public async Task AcquireExclusiveAsync_CanceledWhileDraining_AbandonsReservationAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease operation = await coordinator.BeginOperationAsync();
        using CancellationTokenSource cancellation = new();
        ValueTask<IAsyncDisposable> exclusiveTask = coordinator.AcquireExclusiveAsync(cancellation.Token);
        ValueTask<IOperationLease> blockedTask = coordinator.BeginOperationAsync();
        bool blockedDuringReservation = !blockedTask.IsCompleted;

        await cancellation.CancelAsync();
        await Assert.CatchAsync<OperationCanceledException>(async () => await exclusiveTask);
        IOperationLease resumed = await blockedTask.AsTask().WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(blockedDuringReservation, Is.True);
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(2));
        }

        await resumed.DisposeAsync();
        await operation.DisposeAsync();

        IAsyncDisposable exclusive = await coordinator.AcquireExclusiveAsync().AsTask().WaitAsync(Timeout);
        await exclusive.DisposeAsync();
        Assert.That(coordinator.IsBusy, Is.False);
    }

    [Test]
    public async Task AcquireExclusiveAsync_CanceledWhileWaitingForPreviousExclusive_ThrowsAndKeepsFirstAsync() {
        BusyCoordinator coordinator = new();
        IAsyncDisposable first = await coordinator.AcquireExclusiveAsync();
        using CancellationTokenSource cancellation = new();
        ValueTask<IAsyncDisposable> second = coordinator.AcquireExclusiveAsync(cancellation.Token);

        await cancellation.CancelAsync();
        await Assert.CatchAsync<OperationCanceledException>(async () => await second);

        Assert.That(coordinator.IsBusy, Is.True);
        await first.DisposeAsync();
        Assert.That(coordinator.IsBusy, Is.False);
    }

    [Test]
    public async Task AcquireExclusiveAsync_StoppedByBusyChangedHandlerWhenIdle_ThrowsAndAbandonsReservationAsync() {
        BusyCoordinator coordinator = new();
        int handled = 0;
        coordinator.BusyChanged += (_, _) => {
            if (Interlocked.Increment(ref handled) == 1) {
                coordinator.StopAccepting();
            }
        };

        await Assert.CatchAsync<OperationCanceledException>(async () => await coordinator.AcquireExclusiveAsync());

        coordinator.ResumeAccepting();
        IOperationLease resumed = await coordinator.BeginOperationAsync().AsTask().WaitAsync(Timeout);
        bool busyWhileHeld = coordinator.IsBusy;
        await resumed.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(busyWhileHeld, Is.True);
            Assert.That(coordinator.IsBusy, Is.False);
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
        }
    }

    [Test]
    public async Task AcquireExclusiveAsync_CanceledByBusyChangedHandlerWhenIdle_ThrowsAndAbandonsReservationAsync() {
        BusyCoordinator coordinator = new();
        using CancellationTokenSource cancellation = new();
        int handled = 0;
        coordinator.BusyChanged += (_, _) => {
            if (Interlocked.Increment(ref handled) == 1) {
                cancellation.Cancel();
            }
        };

        await Assert.CatchAsync<OperationCanceledException>(async () => await coordinator.AcquireExclusiveAsync(cancellation.Token));

        IAsyncDisposable next = await coordinator.AcquireExclusiveAsync().AsTask().WaitAsync(Timeout);
        await next.DisposeAsync();
        Assert.That(coordinator.IsBusy, Is.False);
    }

    [Test]
    public async Task WaitForIdleAsync_HoldingExclusiveLease_DoesNotBlockAsync() {
        BusyCoordinator coordinator = new();
        await using IAsyncDisposable exclusive = await coordinator.AcquireExclusiveAsync();

        Task wait = coordinator.WaitForIdleAsync();

        Assert.That(wait.IsCompletedSuccessfully, Is.True);
        await wait;
    }

    [Test]
    public async Task ExclusiveLease_DisposedTwice_ReleasesOnceAsync() {
        BusyCoordinator coordinator = new();
        IAsyncDisposable first = await coordinator.AcquireExclusiveAsync();
        await first.DisposeAsync();
        IAsyncDisposable second = await coordinator.AcquireExclusiveAsync();

        await first.DisposeAsync();

        Assert.That(coordinator.IsBusy, Is.True);
        await second.DisposeAsync();
    }
}
