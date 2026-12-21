using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyCoordinatorEventTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Test]
    public async Task BusyChanged_Operations_FiresOnlyOnBusyTransitionsAsync() {
        BusyCoordinator coordinator = new();
        List<bool> observed = [];
        coordinator.BusyChanged += (_, _) => observed.Add(coordinator.IsBusy);

        IOperationLease first = await coordinator.BeginOperationAsync();
        int afterFirst = observed.Count;
        IOperationLease second = await coordinator.BeginOperationAsync();
        int afterSecond = observed.Count;
        await first.DisposeAsync();
        int afterReleasingOne = observed.Count;
        await second.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(afterFirst, Is.EqualTo(1));
            Assert.That(afterSecond, Is.EqualTo(1));
            Assert.That(afterReleasingOne, Is.EqualTo(1));
            Assert.That(observed, Is.EqualTo(new[] { true, false }));
        }
    }

    [Test]
    public async Task BusyChanged_ExclusiveWithoutOperations_FiresOnAcquireAndReleaseAsync() {
        BusyCoordinator coordinator = new();
        int count = 0;
        coordinator.BusyChanged += (_, _) => Interlocked.Increment(ref count);

        IAsyncDisposable exclusive = await coordinator.AcquireExclusiveAsync();
        int afterAcquire = count;
        await exclusive.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(afterAcquire, Is.EqualTo(1));
            Assert.That(count, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task BusyChanged_ExclusiveWhileOperationActive_DoesNotFireUntilIdleAsync() {
        BusyCoordinator coordinator = new();
        int count = 0;
        IOperationLease operation = await coordinator.BeginOperationAsync();
        coordinator.BusyChanged += (_, _) => Interlocked.Increment(ref count);

        ValueTask<IAsyncDisposable> exclusiveTask = coordinator.AcquireExclusiveAsync();
        await operation.DisposeAsync();
        IAsyncDisposable exclusive = await exclusiveTask.AsTask().WaitAsync(Timeout);
        int whileHeld = count;
        await exclusive.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileHeld, Is.Zero);
            Assert.That(count, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task BusyChanged_HandlerReadsIsBusyAndRegistersOperation_DoesNotDeadlockAsync() {
        BusyCoordinator coordinator = new();
        List<IOperationLease> leases = [];
        bool? busyInHandler = null;
        coordinator.BusyChanged += (_, _) => {
            busyInHandler ??= coordinator.IsBusy;
            if (leases.Count == 0) {
                leases.Add(coordinator.BeginOperationAsync().AsTask().GetAwaiter().GetResult());
            }
        };

        await Task.Run(async () => {
            IOperationLease lease = await coordinator.BeginOperationAsync();
            await lease.DisposeAsync();
        }).WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(busyInHandler, Is.True);
            Assert.That(leases, Has.Count.EqualTo(1));
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(1));
        }

        await leases[0].DisposeAsync();
    }

    [Test]
    public async Task BusyChanged_HandlerThrows_IsLoggedAndOthersStillRunAsync() {
        ListLogger<BusyCoordinator> logger = new();
        BusyCoordinator coordinator = new(logger);
        int secondHandlerCalls = 0;
        coordinator.BusyChanged += (_, _) => throw new InvalidOperationException("handler failure");
        coordinator.BusyChanged += (_, _) => secondHandlerCalls++;

        IOperationLease lease = await coordinator.BeginOperationAsync();

        ListLogger<BusyCoordinator>.LogEntry entry = logger.Of(LogLevel.Warning).Single();
        using (Assert.EnterMultipleScope()) {
            Assert.That(secondHandlerCalls, Is.EqualTo(1));
            Assert.That(entry.EventId.Id, Is.EqualTo(2301));
            Assert.That(entry.Exception, Is.InstanceOf<InvalidOperationException>());
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(1));
        }

        await lease.DisposeAsync();
    }

    [Test]
    public async Task BusyChanged_HandlerThrowsAndLoggerThrows_DoesNotBreakEventLoopAsync() {
        BusyCoordinator coordinator = new(new ThrowingLogger());
        int secondHandlerCalls = 0;
        coordinator.BusyChanged += (_, _) => throw new InvalidOperationException("handler failure");
        coordinator.BusyChanged += (_, _) => secondHandlerCalls++;

        IOperationLease lease = await coordinator.BeginOperationAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(secondHandlerCalls, Is.EqualTo(1));
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(1));
        }

        await lease.DisposeAsync();
    }

    [Test]
    public async Task ActivityChanged_HandlerThrowsAndLoggerThrows_DoesNotBreakEventLoopAsync() {
        BusyCoordinator coordinator = new(new ThrowingLogger());
        int secondHandlerCalls = 0;
        coordinator.ActivityChanged += (_, _) => throw new InvalidOperationException("handler failure");
        coordinator.ActivityChanged += (_, _) => secondHandlerCalls++;

        IOperationLease lease = await coordinator.BeginOperationAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(secondHandlerCalls, Is.EqualTo(1));
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(1));
        }

        await lease.DisposeAsync();
    }

    [Test]
    public async Task KeyActivityChanged_HandlerThrowsAndLoggerThrows_DoesNotBreakEventLoopAsync() {
        BusyCoordinator coordinator = new(new ThrowingLogger());
        int secondHandlerCalls = 0;
        coordinator.KeyActivityChanged += (_, _) => throw new InvalidOperationException("handler failure");
        coordinator.KeyActivityChanged += (_, _) => secondHandlerCalls++;

        IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "a" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(secondHandlerCalls, Is.EqualTo(1));
            Assert.That(coordinator.IsKeyActive("a"), Is.True);
        }

        await lease.DisposeAsync();
        Assert.That(secondHandlerCalls, Is.EqualTo(2));
    }

    private sealed class ThrowingLogger : ILogger<BusyCoordinator> {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) {
            throw new InvalidOperationException("logger failure");
        }
    }
}
