using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class RebuildBusyEvaluatorTests {
    private ListLogger<RebuildBusyEvaluatorTests> logger = null!;

    [SetUp]
    public void SetUp() {
        logger = new ListLogger<RebuildBusyEvaluatorTests>();
    }

    [Test]
    public void IsBusy_NoSourceBusy_ReturnsFalse() {
        RebuildBusyEvaluator sut = Create(("a", () => false), ("b", () => false));

        Assert.That(sut.IsBusy(), Is.False);
    }

    [Test]
    public void IsBusy_CloseInProgress_ReturnsTrueWithoutCallingOtherSources() {
        int otherCalls = 0;
        RebuildBusyEvaluator sut = Create(
            ("CloseState", () => true),
            ("Other", () => {
                otherCalls++;
                return false;
            })
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsBusy(), Is.True);
            Assert.That(otherCalls, Is.EqualTo(0));
        }
    }

    [Test]
    public async Task IsBusy_CoordinatorBusy_ReturnsTrueAsync() {
        BusyCoordinator coordinator = new();
        RebuildBusyEvaluator sut = Create(("BusyCoordinator", () => coordinator.IsBusy));
        bool idle = sut.IsBusy();

        await using IOperationLease lease = await coordinator.BeginOperationAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(idle, Is.False);
            Assert.That(sut.IsBusy(), Is.True);
        }
    }

    [Test]
    public void IsBusy_AppFuncBusy_ReturnsTrue() {
        RebuildBusyEvaluator sut = Create(("CloseState", () => false), ("IsBusy", () => true));

        Assert.That(sut.IsBusy(), Is.True);
    }

    [Test]
    public void IsBusy_CoordinatorNull_UsesOnlyOtherSources() {
        IBusyCoordinator? coordinator = null;
        RebuildBusyEvaluator sut = Create(
            ("BusyCoordinator", () => coordinator?.IsBusy ?? false),
            ("IsBusy", () => true)
        );

        Assert.That(sut.IsBusy(), Is.True);
    }

    [TestCase(false, false, false)]
    [TestCase(true, false, true)]
    [TestCase(false, true, true)]
    [TestCase(true, true, true)]
    public void IsBusy_BothCoordinatorAndFuncSet_ReturnsTrueIfEither(bool coordinatorBusy, bool funcBusy, bool expected) {
        RebuildBusyEvaluator sut = Create(("BusyCoordinator", () => coordinatorBusy), ("IsBusy", () => funcBusy));

        Assert.That(sut.IsBusy(), Is.EqualTo(expected));
    }

    [Test]
    public void IsBusy_CoordinatorThrows_TreatedAsNotBusyAndLogsEventAndDoesNotHideOtherSources() {
        RebuildBusyEvaluator throwing = Create(("BusyCoordinator", () => throw new InvalidOperationException("boom")));
        RebuildBusyEvaluator withBusyOther = Create(
            ("BusyCoordinator", () => throw new InvalidOperationException("boom")),
            ("IsBusy", () => true)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(throwing.IsBusy(), Is.False);
            Assert.That(withBusyOther.IsBusy(), Is.True);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(2));
            Assert.That(logger.Of(LogLevel.Warning).All(entry => entry.EventId.Id == 4118), Is.True);
            Assert.That(logger.Of(LogLevel.Warning)[0].Message, Does.Contain("BusyCoordinator"));
        }
    }

    [Test]
    public async Task Scheduler_CoordinatorBusy_DefersRebuildUntilOperationEndsAsync() {
        FakeTimeProvider time = new();
        BusyCoordinator coordinator = new();
        List<IReadOnlyList<string>> rebuilds = [];
        RebuildBusyEvaluator evaluator = Create(("BusyCoordinator", () => coordinator.IsBusy));
        WebViewRebuildScheduler scheduler = new(
            time,
            TimeSpan.FromSeconds(3),
            TimeSpan.FromSeconds(3),
            evaluator.IsBusy,
            () => true,
            reasons => {
                rebuilds.Add(reasons);
                return Task.CompletedTask;
            },
            action => action(),
            new ListLogger<WebViewRebuildScheduler>()
        );
        IOperationLease lease = await coordinator.BeginOperationAsync();

        scheduler.Trigger("busy");
        for (int i = 0; i < 4; i++) {
            time.Advance(TimeSpan.FromSeconds(3));
        }

        int countWhileBusy = rebuilds.Count;
        await lease.DisposeAsync();
        time.Advance(TimeSpan.FromSeconds(3));

        using (Assert.EnterMultipleScope()) {
            Assert.That(countWhileBusy, Is.EqualTo(0));
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { "busy" }));
        }

        scheduler.Stop();
    }

    private RebuildBusyEvaluator Create(params (string Name, Func<bool> Probe)[] sources) {
        return new RebuildBusyEvaluator(sources, logger);
    }
}
