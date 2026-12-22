using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyCoordinatorStopTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Test]
    public async Task StopAccepting_ThenBeginOrAcquire_ThrowsOperationCanceledExceptionAsync() {
        BusyCoordinator coordinator = new();

        coordinator.StopAccepting();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.IsAccepting, Is.False);
            await Assert.CatchAsync<OperationCanceledException>(async () => await coordinator.BeginOperationAsync());
            await Assert.CatchAsync<OperationCanceledException>(async () => await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" }));
            await Assert.CatchAsync<OperationCanceledException>(async () => await coordinator.AcquireExclusiveAsync());
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.IsBusy, Is.False);
        }
    }

    [Test]
    public async Task BackgroundLoop_StopThenResume_ContinuesUntilStoppingTokenIsCanceledAsync() {
        BusyCoordinator coordinator = new();
        using CancellationTokenSource stopping = new();
        using SemaphoreSlim leaseHeld = new(0);
        using SemaphoreSlim interrupted = new(0);
        Task loop = RunLoopAsync();

        Assert.That(await leaseHeld.WaitAsync(Timeout), Is.True);
        coordinator.StopAccepting();

        // 第一次中斷來自進行中的租約被取消，第二次來自停止期間登記被拒絕。
        Assert.That(await interrupted.WaitAsync(Timeout), Is.True);
        Assert.That(await interrupted.WaitAsync(Timeout), Is.True);
        coordinator.ResumeAccepting();

        Assert.That(await leaseHeld.WaitAsync(Timeout), Is.True);
        await stopping.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await loop.WaitAsync(Timeout));
        Assert.That(loop.IsCanceled, Is.True);

        async Task RunLoopAsync() {
            while (true) {
                try {
                    await using IOperationLease lease = await coordinator.BeginOperationAsync(cancellationToken: stopping.Token);
                    leaseHeld.Release();
                    await Task.Delay(System.Threading.Timeout.Infinite, lease.CancellationToken);
                } catch (OperationCanceledException) when (!stopping.IsCancellationRequested) {
                    interrupted.Release();
                    await Task.Delay(TimeSpan.FromMilliseconds(10), stopping.Token);
                }
            }
        }
    }

    [Test]
    public async Task StopAccepting_Default_CancelsActiveLeaseTokensAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease lease = await coordinator.BeginOperationAsync();

        coordinator.StopAccepting();

        Assert.That(lease.CancellationToken.IsCancellationRequested, Is.True);
        await lease.DisposeAsync();
    }

    [Test]
    public async Task StopAccepting_WithoutCancel_KeepsTokensThenEscalationCancelsThemAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease lease = await coordinator.BeginOperationAsync();

        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });
        bool canceledAfterSoftStop = lease.CancellationToken.IsCancellationRequested;
        bool acceptingAfterSoftStop = coordinator.IsAccepting;
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = true });

        using (Assert.EnterMultipleScope()) {
            Assert.That(canceledAfterSoftStop, Is.False);
            Assert.That(acceptingAfterSoftStop, Is.False);
            Assert.That(lease.CancellationToken.IsCancellationRequested, Is.True);
        }

        await lease.DisposeAsync();
    }

    [Test]
    public async Task StopAccepting_WithoutCancel_StillWakesWaitersAndRejectsNewOperationsAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease holder = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        ValueTask<IOperationLease> keyedWaiter = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });

        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });

        await Assert.CatchAsync<OperationCanceledException>(async () => await keyedWaiter);
        await Assert.CatchAsync<OperationCanceledException>(async () => await coordinator.BeginOperationAsync());
        await holder.DisposeAsync();
        Assert.That(coordinator.ActiveOperationCount, Is.Zero);
    }

    [Test]
    public async Task StopAccepting_WakesKeyedWaiterExclusiveBlockedOperationAndWaitingExclusiveAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease holder = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        ValueTask<IOperationLease> keyedWaiter = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        ValueTask<IAsyncDisposable> firstExclusive = coordinator.AcquireExclusiveAsync();
        ValueTask<IOperationLease> blockedByExclusive = coordinator.BeginOperationAsync();
        ValueTask<IAsyncDisposable> secondExclusive = coordinator.AcquireExclusiveAsync();

        coordinator.StopAccepting();

        using (Assert.EnterMultipleScope()) {
            await Assert.CatchAsync<OperationCanceledException>(async () => await keyedWaiter);
            await Assert.CatchAsync<OperationCanceledException>(async () => await firstExclusive);
            await Assert.CatchAsync<OperationCanceledException>(async () => await blockedByExclusive);
            await Assert.CatchAsync<OperationCanceledException>(async () => await secondExclusive);
        }

        await holder.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.IsBusy, Is.False);
            Assert.That(coordinator.KeyedGateCount, Is.Zero);
        }
    }

    [Test]
    public void StopAccepting_CalledRepeatedly_IsIdempotent() {
        BusyCoordinator coordinator = new();

        coordinator.StopAccepting();

        Assert.DoesNotThrow(() => coordinator.StopAccepting());
        Assert.That(coordinator.IsAccepting, Is.False);
    }

    [Test]
    public async Task StopAccepting_DoesNotCompleteWaitForIdleAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease lease = await coordinator.BeginOperationAsync();
        Task wait = coordinator.WaitForIdleAsync();

        coordinator.StopAccepting();
        bool completedByStop = wait.IsCompleted;
        await lease.DisposeAsync();
        await wait.WaitAsync(Timeout);

        Assert.That(completedByStop, Is.False);
    }

    [Test]
    public async Task ResumeAccepting_AfterStop_AcceptsNewOperationsWithFreshTokensAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease before = await coordinator.BeginOperationAsync();
        coordinator.StopAccepting();

        coordinator.ResumeAccepting();
        IOperationLease after = await coordinator.BeginOperationAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.IsAccepting, Is.True);
            Assert.That(after.CancellationToken.IsCancellationRequested, Is.False);
            Assert.That(before.CancellationToken.IsCancellationRequested, Is.True);
        }

        await before.DisposeAsync();
        await after.DisposeAsync();
    }

    [Test]
    public async Task ResumeAccepting_NeverStopped_HasNoEffectAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease lease = await coordinator.BeginOperationAsync();

        coordinator.ResumeAccepting();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.IsAccepting, Is.True);
            Assert.That(lease.CancellationToken.IsCancellationRequested, Is.False);
        }

        coordinator.StopAccepting();
        Assert.That(lease.CancellationToken.IsCancellationRequested, Is.True);
        await lease.DisposeAsync();
    }

    [Test]
    public async Task ResumeAccepting_AfterSoftStopThenHardStop_CancelsOldLeaseAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease oldLease = await coordinator.BeginOperationAsync();
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });
        coordinator.ResumeAccepting();
        IOperationLease newLease = await coordinator.BeginOperationAsync();
        bool newLeaseFresh = !newLease.CancellationToken.IsCancellationRequested;
        bool oldLeaseUntouched = !oldLease.CancellationToken.IsCancellationRequested;

        coordinator.StopAccepting();

        using (Assert.EnterMultipleScope()) {
            Assert.That(newLeaseFresh, Is.True);
            Assert.That(oldLeaseUntouched, Is.True);
            Assert.That(oldLease.CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(newLease.CancellationToken.IsCancellationRequested, Is.True);
        }

        await oldLease.DisposeAsync();
        await newLease.DisposeAsync();
    }

    [Test]
    public async Task ResumeAccepting_AfterSoftStop_WaitersCanBeRegisteredAgainAsync() {
        BusyCoordinator coordinator = new();
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });
        coordinator.ResumeAccepting();
        IOperationLease holder = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });

        ValueTask<IOperationLease> waiter = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        bool waiting = !waiter.IsCompleted;
        await holder.DisposeAsync();
        IOperationLease second = await waiter.AsTask().WaitAsync(Timeout);

        Assert.That(waiting, Is.True);
        await second.DisposeAsync();
    }

    [Test]
    public async Task StopAccepting_CancellationCallbackResumesOnAnotherThread_DoesNotDeadlockAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease lease = await coordinator.BeginOperationAsync();
        bool resumeFinishedInsideCallback = false;
        using CancellationTokenRegistration registration = lease.CancellationToken.Register(() => {
            // 回呼同步等待另一個執行緒完成恢復，停止流程若在持有恢復需要的鎖時取消，這裡會逾時。
            resumeFinishedInsideCallback = Task.Run(coordinator.ResumeAccepting).Wait(Timeout);
        });

        Task stop = Task.Run(() => coordinator.StopAccepting());
        await stop.WaitAsync(Timeout);

        IOperationLease afterResume = await coordinator.BeginOperationAsync();
        using (Assert.EnterMultipleScope()) {
            Assert.That(resumeFinishedInsideCallback, Is.True);
            Assert.That(lease.CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(coordinator.IsAccepting, Is.True);
            Assert.That(afterResume.CancellationToken.IsCancellationRequested, Is.False);
        }

        await afterResume.DisposeAsync();
        await lease.DisposeAsync();
    }

    [Test]
    public async Task StopAccepting_ResumeBeforeCancelFinishes_DoesNotLeaveCanceledSourcesAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease lease = await coordinator.BeginOperationAsync();
        using CancellationTokenRegistration registration = lease.CancellationToken.Register(
            () => coordinator.ResumeAccepting()
        );

        coordinator.StopAccepting();

        IOperationLease fresh = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        ValueTask<IOperationLease> waiter = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        bool waiting = !waiter.IsCompleted;
        await fresh.DisposeAsync();
        IOperationLease second = await waiter.AsTask().WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(waiting, Is.True);
            Assert.That(second.CancellationToken.IsCancellationRequested, Is.False);
        }

        await second.DisposeAsync();
        await lease.DisposeAsync();
    }
}
