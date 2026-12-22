using System.Collections.Concurrent;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyCoordinatorKeyMonitorTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Test]
    public void IsKeyActive_NoOperations_ReturnsFalse() {
        BusyCoordinator coordinator = new();

        Assert.That(coordinator.IsKeyActive("a"), Is.False);
    }

    [Test]
    public async Task IsKeyActive_OperationWithKey_TrueUntilLeaseDisposedAsync() {
        BusyCoordinator coordinator = new();

        IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        bool whileHeld = coordinator.IsKeyActive("a");
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileHeld, Is.True);
            Assert.That(coordinator.IsKeyActive("a"), Is.False);
        }
    }

    [Test]
    public async Task KeyActivityChanged_FirstOperationOfKey_RaisesActiveTrueOnceAsync() {
        BusyCoordinator coordinator = new();
        List<(string Key, bool IsActive)> events = Observe(coordinator);

        IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(events, Is.EqualTo(new[] { ("a", true) }));
            Assert.That(coordinator.IsKeyActive("a"), Is.True);
        }

        await lease.DisposeAsync();
    }

    [Test]
    public async Task KeyActivityChanged_SecondOperationSameKey_DoesNotRaiseAgainAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease first = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        List<(string Key, bool IsActive)> events = Observe(coordinator);

        ValueTask<IOperationLease> secondTask = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        await first.DisposeAsync();
        IOperationLease second = await secondTask.AsTask().WaitAsync(Timeout);
        await second.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[] { ("a", false) }));
    }

    [Test]
    public async Task KeyActivityChanged_LastLeaseDisposed_RaisesActiveFalseOnceAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        List<(string Key, bool IsActive)> events = Observe(coordinator);

        await lease.DisposeAsync();
        await lease.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[] { ("a", false) }));
    }

    [Test]
    public async Task KeyActivityChanged_DifferentKeys_RaiseIndependentlyAsync() {
        BusyCoordinator coordinator = new();
        List<(string Key, bool IsActive)> events = Observe(coordinator);

        IOperationLease a = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        IOperationLease b = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "b" });
        await a.DisposeAsync();
        bool bStillActive = coordinator.IsKeyActive("b");
        await b.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(events, Is.EqualTo(new[] { ("a", true), ("b", true), ("a", false), ("b", false) }));
            Assert.That(bStillActive, Is.True);
        }
    }

    [Test]
    public async Task IsKeyActive_SameKeyWaiterQueued_CountsWaiterAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease first = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        ValueTask<IOperationLease> secondTask = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });

        await first.DisposeAsync();
        bool afterFirst = coordinator.IsKeyActive("a");
        IOperationLease second = await secondTask.AsTask().WaitAsync(Timeout);
        await second.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(afterFirst, Is.True);
            Assert.That(coordinator.IsKeyActive("a"), Is.False);
        }
    }

    [Test]
    public async Task IsKeyActive_KeysAreOrdinal_CaseDiffersAsync() {
        BusyCoordinator coordinator = new();

        IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "A" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.IsKeyActive("A"), Is.True);
            Assert.That(coordinator.IsKeyActive("a"), Is.False);
        }

        await lease.DisposeAsync();
    }

    [Test]
    public async Task KeyActivityChanged_HandlerReadsIsKeyActive_SeesLatestStateAsync() {
        BusyCoordinator coordinator = new();
        List<bool> seen = [];
        coordinator.KeyActivityChanged += (_, e) => seen.Add(coordinator.IsKeyActive(e.Key));

        IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        await lease.DisposeAsync();

        Assert.That(seen, Is.EqualTo(new[] { true, false }));
    }

    [Test]
    public async Task KeyActivityChanged_Stress200ConcurrentOperations_EventsAreBalancedAndKeyEndsInactiveAsync() {
        BusyCoordinator coordinator = new();
        string[] keys = ["k0", "k1", "k2", "k3"];
        ConcurrentQueue<(string Key, bool IsActive)> events = new();
        coordinator.KeyActivityChanged += (_, e) => events.Enqueue((e.Key, e.IsActive));

        Task[] tasks = Enumerable.Range(0, 200).Select(index => Task.Run(async () => {
            IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = keys[index % keys.Length] });
            await Task.Yield();
            await lease.DisposeAsync();
        })).ToArray();
        await Task.WhenAll(tasks).WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            foreach (string key in keys) {
                Assert.That(events.Count(e => e.Key == key && e.IsActive), Is.EqualTo(events.Count(e => e.Key == key && !e.IsActive)));
                Assert.That(coordinator.IsKeyActive(key), Is.False);
            }

            Assert.That(coordinator.KeyedGateCount, Is.EqualTo(0));
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(0));
        }
    }

    [Test]
    public void IsKeyActive_NullKey_ThrowsArgumentNullException() {
        BusyCoordinator coordinator = new();

        Assert.Throws<ArgumentNullException>(() => coordinator.IsKeyActive(null!));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void IsKeyActive_BlankKey_ThrowsArgumentException(string key) {
        BusyCoordinator coordinator = new();

        Assert.Throws<ArgumentException>(() => coordinator.IsKeyActive(key));
    }

    [Test]
    public async Task KeyActivityChanged_OperationWithNullKey_RaisesNoKeyEventAsync() {
        BusyCoordinator coordinator = new();
        List<(string Key, bool IsActive)> events = Observe(coordinator);

        IOperationLease lease = await coordinator.BeginOperationAsync();
        await lease.DisposeAsync();

        Assert.That(events, Is.Empty);
    }

    [Test]
    public async Task KeyActivityChanged_ExclusiveLease_RaisesNoKeyEventAsync() {
        BusyCoordinator coordinator = new();
        List<(string Key, bool IsActive)> events = Observe(coordinator);

        IAsyncDisposable exclusive = await coordinator.AcquireExclusiveAsync();
        await exclusive.DisposeAsync();

        Assert.That(events, Is.Empty);
    }

    [Test]
    public async Task KeyActivityChanged_BeginOperationCancelledWhileWaiting_RaisesBalancedEventsAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease first = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        List<(string Key, bool IsActive)> events = Observe(coordinator);
        using CancellationTokenSource cancellation = new();

        ValueTask<IOperationLease> waiting = coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" }, cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.CatchAsync<OperationCanceledException>(async () => await waiting);
        bool activeWhileFirstHeld = coordinator.IsKeyActive("a");
        await first.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(activeWhileFirstHeld, Is.True);
            Assert.That(events, Is.EqualTo(new[] { ("a", false) }));
            Assert.That(coordinator.IsKeyActive("a"), Is.False);
        }
    }

    [Test]
    public async Task KeyActivityChanged_CancelledAfterPermitAcquiredAsOnlyHolder_RaisesInactiveFromFailurePathAsync() {
        BusyCoordinator coordinator = new();
        List<(string Key, bool IsActive)> events = Observe(coordinator);
        using CancellationTokenSource cancellation = new();
        coordinator.KeyPermitAcquiredHook = (_, _) => cancellation.Cancel();

        await Assert.CatchAsync<OperationCanceledException>(
            async () => await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" }, cancellation.Token)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(events, Is.EqualTo(new[] { ("a", true), ("a", false) }));
            Assert.That(coordinator.IsKeyActive("a"), Is.False);
            Assert.That(coordinator.KeyedGateCount, Is.EqualTo(0));
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(0));
        }
    }

    [Test]
    public async Task KeyActivityChanged_HandlerThrows_OtherHandlerStillCalledAndWarningLoggedAsync() {
        ListLogger<BusyCoordinator> logger = new();
        BusyCoordinator coordinator = new(logger);
        int called = 0;
        coordinator.KeyActivityChanged += (_, _) => throw new InvalidOperationException("boom");
        coordinator.KeyActivityChanged += (_, _) => called++;

        IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(called, Is.EqualTo(2));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 2302), Is.EqualTo(2));
        }
    }

    private static List<(string Key, bool IsActive)> Observe(BusyCoordinator coordinator) {
        List<(string Key, bool IsActive)> events = [];
        coordinator.KeyActivityChanged += (_, e) => events.Add((e.Key, e.IsActive));
        return events;
    }
}
