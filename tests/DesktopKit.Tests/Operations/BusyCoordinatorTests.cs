using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyCoordinatorTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Test]
    public void NewCoordinator_IsIdleAndAccepting() {
        BusyCoordinator coordinator = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.IsBusy, Is.False);
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.IsAccepting, Is.True);
        }
    }

    [Test]
    public async Task BeginOperationAsync_TwoUnkeyedOperations_BothEnterImmediatelyAsync() {
        BusyCoordinator coordinator = new();

        ValueTask<IOperationLease> firstTask = coordinator.BeginOperationAsync();
        ValueTask<IOperationLease> secondTask = coordinator.BeginOperationAsync();
        bool bothImmediate = firstTask.IsCompletedSuccessfully && secondTask.IsCompletedSuccessfully;
        IOperationLease first = await firstTask;
        IOperationLease second = await secondTask;

        using (Assert.EnterMultipleScope()) {
            Assert.That(bothImmediate, Is.True);
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(2));
            Assert.That(coordinator.IsBusy, Is.True);
        }

        await first.DisposeAsync();
        await second.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.IsBusy, Is.False);
        }
    }

    [Test]
    public async Task BeginOperationAsync_SameKey_SecondWaitsForFirstReleaseAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease first = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "account-1" });

        ValueTask<IOperationLease> secondTask = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "account-1" });
        bool completedBeforeRelease = secondTask.IsCompleted;
        int countWhileWaiting = coordinator.ActiveOperationCount;
        await first.DisposeAsync();
        IOperationLease second = await secondTask.AsTask().WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(completedBeforeRelease, Is.False);
            Assert.That(countWhileWaiting, Is.EqualTo(2));
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(1));
        }

        await second.DisposeAsync();
        Assert.That(coordinator.ActiveOperationCount, Is.Zero);
    }

    [Test]
    public async Task BeginOperationAsync_DifferentKeys_RunInParallelAsync() {
        BusyCoordinator coordinator = new();

        ValueTask<IOperationLease> firstTask = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        ValueTask<IOperationLease> secondTask = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "b" });
        bool bothImmediate = firstTask.IsCompletedSuccessfully && secondTask.IsCompletedSuccessfully;
        await (await firstTask).DisposeAsync();
        await (await secondTask).DisposeAsync();

        Assert.That(bothImmediate, Is.True);
    }

    [Test]
    public async Task BeginOperationAsync_KeysDifferingOnlyByCase_AreDifferentKeysAsync() {
        BusyCoordinator coordinator = new();

        ValueTask<IOperationLease> firstTask = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "Key" });
        ValueTask<IOperationLease> secondTask = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "key" });
        bool bothImmediate = firstTask.IsCompletedSuccessfully && secondTask.IsCompletedSuccessfully;
        await (await firstTask).DisposeAsync();
        await (await secondTask).DisposeAsync();

        Assert.That(bothImmediate, Is.True);
    }

    [Test]
    public async Task BeginOperationAsync_SameKeyWaiterCanceled_RestoresCountAndKeepsFirstLeaseAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease first = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        using CancellationTokenSource cancellation = new();
        ValueTask<IOperationLease> second = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" }, cancellation.Token);

        await cancellation.CancelAsync();
        await Assert.CatchAsync<OperationCanceledException>(async () => await second);

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(1));
            Assert.That(coordinator.KeyedGateCount, Is.EqualTo(1));
        }

        await first.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.KeyedGateCount, Is.Zero);
            Assert.That(coordinator.IsBusy, Is.False);
        }
    }

    [Test]
    public async Task BeginOperationAsync_ThousandDistinctKeys_LeavesNoKeyedGatesAsync() {
        BusyCoordinator coordinator = new();

        for (int i = 0; i < 1000; i++) {
            await using IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = $"key-{i}" });
        }

        Assert.That(coordinator.KeyedGateCount, Is.Zero);
    }

    [Test]
    public async Task OperationLease_Token_CancelsOnReleaseAndOnCallerCancellationAsync() {
        BusyCoordinator coordinator = new();
        using CancellationTokenSource caller = new();
        IOperationLease lease = await coordinator.BeginOperationAsync(null, caller.Token);
        IOperationLease other = await coordinator.BeginOperationAsync();
        bool initiallyCanceled = lease.CancellationToken.IsCancellationRequested;

        await caller.CancelAsync();
        bool canceledByCaller = lease.CancellationToken.IsCancellationRequested;
        bool otherStillActive = !other.CancellationToken.IsCancellationRequested;
        await other.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(initiallyCanceled, Is.False);
            Assert.That(canceledByCaller, Is.True);
            Assert.That(otherStillActive, Is.True);
            Assert.That(other.CancellationToken.IsCancellationRequested, Is.True);
        }

        await lease.DisposeAsync();
    }

    [Test]
    public async Task OperationLease_DisposedTwice_DoesNotMakeCountNegativeAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease first = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        IOperationLease second = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "other" });

        await first.DisposeAsync();
        await first.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(1));
            Assert.That(coordinator.KeyedGateCount, Is.EqualTo(1));
        }

        await second.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.KeyedGateCount, Is.Zero);
        }
    }

    [TestCase("")]
    [TestCase("  ")]
    public async Task BeginOperationAsync_BlankKey_ThrowsArgumentExceptionAndKeepsCountAsync(string key) {
        BusyCoordinator coordinator = new();

        await Assert.ThrowsAsync<ArgumentException>(async () => await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = key }));

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.IsBusy, Is.False);
        }
    }

    [Test]
    public async Task WaitForIdleAsync_NoOperations_CompletesImmediatelyAsync() {
        BusyCoordinator coordinator = new();

        Task wait = coordinator.WaitForIdleAsync();

        Assert.That(wait.IsCompletedSuccessfully, Is.True);
        await wait;
    }

    [Test]
    public async Task WaitForIdleAsync_WithOperations_CompletesAfterLastReleaseAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease first = await coordinator.BeginOperationAsync();
        IOperationLease second = await coordinator.BeginOperationAsync();
        Task firstWaiter = coordinator.WaitForIdleAsync();
        Task secondWaiter = coordinator.WaitForIdleAsync();

        await first.DisposeAsync();
        bool completedAfterFirst = firstWaiter.IsCompleted || secondWaiter.IsCompleted;
        await second.DisposeAsync();
        await Task.WhenAll(firstWaiter, secondWaiter).WaitAsync(Timeout);

        Assert.That(completedAfterFirst, Is.False);
    }

    [Test]
    public async Task WaitForIdleAsync_TokenCanceled_ThrowsOperationCanceledExceptionAsync() {
        BusyCoordinator coordinator = new();
        await using IOperationLease lease = await coordinator.BeginOperationAsync();
        using CancellationTokenSource cancellation = new();
        Task wait = coordinator.WaitForIdleAsync(cancellation.Token);

        await cancellation.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await wait);
    }

    [Test]
    public async Task BeginOperationAsync_ConcurrentOperationsAcrossFiveKeys_NeverOverlapWithinKeyAsync() {
        BusyCoordinator coordinator = new();
        int[] inside = new int[5];
        int[] maximum = new int[5];
        object maximumLock = new();

        await Task.WhenAll(Enumerable.Range(0, 200).Select(async index => {
            await Task.Yield();
            int slot = index % 5;
            await using IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = $"key-{slot}" });
            int now = Interlocked.Increment(ref inside[slot]);
            lock (maximumLock) {
                maximum[slot] = Math.Max(maximum[slot], now);
            }

            await Task.Yield();
            Interlocked.Decrement(ref inside[slot]);
        })).WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(maximum, Has.All.EqualTo(1));
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.IsBusy, Is.False);
            Assert.That(coordinator.KeyedGateCount, Is.Zero);
        }
    }

    [TestCase(null)]
    [TestCase("k")]
    public async Task BeginOperationAsync_TokenAlreadyCanceled_ThrowsWithoutRegisteringAsync(string? key) {
        BusyCoordinator coordinator = new();
        int busyChanges = 0;
        coordinator.BusyChanged += (_, _) => Interlocked.Increment(ref busyChanges);
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = key }, cancellation.Token));

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.IsBusy, Is.False);
            Assert.That(coordinator.KeyedGateCount, Is.Zero);
            Assert.That(busyChanges, Is.Zero);
        }

        await coordinator.WaitForIdleAsync().WaitAsync(Timeout);
    }

    [Test]
    public async Task BeginOperationAsync_CanceledAfterKeyPermitAcquired_ReleasesPermitForNextWaiterAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease holder = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" });
        using CancellationTokenSource cancelFirst = new();
        using CancellationTokenSource cancelSecond = new();
        int acquisitions = 0;
        TaskCompletionSource<int> canceledIndexSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
        coordinator.KeyPermitAcquiredHook = (_, token) => {
            // 不依賴等待者的取得順序：先取得許可的那一個，在檢查取消之前被取消。
            if (Interlocked.Increment(ref acquisitions) == 1) {
                int index = token == cancelFirst.Token ? 0 : 1;
                (index == 0 ? cancelFirst : cancelSecond).Cancel();
                canceledIndexSource.SetResult(index);
            }
        };
        ValueTask<IOperationLease>[] waiters = [
            coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" }, cancelFirst.Token),
            coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" }, cancelSecond.Token)
        ];
        int countWhileWaiting = coordinator.ActiveOperationCount;

        await holder.DisposeAsync();

        // 許可的續行在執行緒集區執行，等 hook 回報被取消的索引之後才讀取，避免讀到尚未寫入的值。
        int canceledIndex = await canceledIndexSource.Task.WaitAsync(Timeout);

        // 取得許可的作業被取消，另一個作業必須在許可歸還之後取得租約。
        await Assert.CatchAsync<OperationCanceledException>(async () => await waiters[canceledIndex == 0 ? 0 : 1]);
        IOperationLease survivorLease = await waiters[canceledIndex == 0 ? 1 : 0].AsTask().WaitAsync(Timeout);
        Task idle = coordinator.WaitForIdleAsync();
        bool idleWhileHeld = idle.IsCompleted;
        await survivorLease.DisposeAsync();
        await idle.WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(countWhileWaiting, Is.EqualTo(3));
            Assert.That(acquisitions, Is.EqualTo(2));
            Assert.That(idleWhileHeld, Is.False);
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.IsBusy, Is.False);
            Assert.That(coordinator.KeyedGateCount, Is.Zero);
        }
    }

    [Test]
    public async Task BeginOperationAsync_HookThrowsAfterKeyPermitAcquired_ReleasesPermitAsync() {
        BusyCoordinator coordinator = new();
        int calls = 0;
        coordinator.KeyPermitAcquiredHook = (_, _) => {
            if (Interlocked.Increment(ref calls) == 1) {
                throw new InvalidOperationException("hook failure");
            }
        };

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" }));
        IOperationLease next = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "k" }).AsTask().WaitAsync(Timeout);
        await next.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.ActiveOperationCount, Is.Zero);
            Assert.That(coordinator.KeyedGateCount, Is.Zero);
        }
    }
}
