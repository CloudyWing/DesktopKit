using System.Windows.Threading;
using CloudyWing.DesktopKit.Tests.Support;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Recovery;

[TestFixture]
internal sealed class UiThreadWatchdogTests {
    private const long IntervalMilliseconds = 5000;

    private ListLogger<UiThreadWatchdog> logger = null!;
    private int unresponsiveCalls;
    private long tick;
    private bool debuggerAttached;
    private List<TimeSpan> waits = null!;
    private Queue<UiThreadWatchdog.ProbeResult> results = null!;
    private int probeCalls;
    private Action<int>? onProbe;

    [SetUp]
    public void SetUp() {
        logger = new ListLogger<UiThreadWatchdog>();
        unresponsiveCalls = 0;
        tick = 1_000_000;
        debuggerAttached = false;
        waits = [];
        results = new Queue<UiThreadWatchdog.ProbeResult>();
        probeCalls = 0;
        onProbe = null;
    }

    [Test]
    public void Run_TwelveConsecutiveUnresponsiveWithDefaultTimeout_CallsOnUnresponsiveOnceAndEnds() {
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 12);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60));

        sut.Run();

        using (Assert.EnterMultipleScope()) {
            Assert.That(unresponsiveCalls, Is.EqualTo(1));
            Assert.That(probeCalls, Is.EqualTo(12));
            Assert.That(waits, Has.Count.EqualTo(11));
            Assert.That(waits, Has.All.EqualTo(TimeSpan.FromSeconds(5)));
        }
    }

    [Test]
    public void Run_ElevenUnresponsiveThenStopped_DoesNotCallOnUnresponsive() {
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 11);
        Enqueue(UiThreadWatchdog.ProbeResult.Stopped, 1);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60));

        sut.Run();

        Assert.That(unresponsiveCalls, Is.Zero);
    }

    [Test]
    public void Run_UnresponsiveTimeoutOfTwoSeconds_ThresholdIsOneProbeAndIntervalIsTwoSeconds() {
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 1);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(2));

        sut.Run();

        using (Assert.EnterMultipleScope()) {
            Assert.That(unresponsiveCalls, Is.EqualTo(1));
            Assert.That(probeCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public void Run_UnresponsiveTimeoutOfTwoSeconds_WaitsTwoSecondsBetweenProbes() {
        Enqueue(UiThreadWatchdog.ProbeResult.Responded, 1);
        Enqueue(UiThreadWatchdog.ProbeResult.Stopped, 1);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(2), advance: 2000);

        sut.Run();

        Assert.That(waits, Is.EqualTo(new[] { TimeSpan.FromSeconds(2) }));
    }

    [Test]
    public void Run_TimeoutNotMultipleOfInterval_ThresholdRoundsUp() {
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 7);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(32));

        sut.Run();

        using (Assert.EnterMultipleScope()) {
            Assert.That(unresponsiveCalls, Is.EqualTo(1));
            Assert.That(probeCalls, Is.EqualTo(7));
        }
    }

    [Test]
    public void Run_RespondedInTheMiddle_ResetsCountAndDoesNotCallOnUnresponsive() {
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 11);
        Enqueue(UiThreadWatchdog.ProbeResult.Responded, 1);
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 11);
        Enqueue(UiThreadWatchdog.ProbeResult.Stopped, 1);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60));

        sut.Run();

        Assert.That(unresponsiveCalls, Is.Zero);
    }

    [Test]
    public void Run_TickCountJumpsAfterSleep_ResetsAndDoesNotCountThatRound() {
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 11);
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 1);
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 11);
        Enqueue(UiThreadWatchdog.ProbeResult.Stopped, 1);
        onProbe = call => {
            if (call == 11) {
                tick += TimeSpan.FromHours(1).Ticks / TimeSpan.TicksPerMillisecond;
            }
        };
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60));

        sut.Run();

        Assert.That(unresponsiveCalls, Is.Zero);
    }

    [Test]
    public void Run_TickCountAdvancesLessThanTwoIntervals_StillCounts() {
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 12);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60), advance: IntervalMilliseconds * 2);

        sut.Run();

        Assert.That(unresponsiveCalls, Is.EqualTo(1));
    }

    [Test]
    public void Run_TickCountAdvancesMoreThanTwoIntervals_ResetsEveryRound() {
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 30);
        Enqueue(UiThreadWatchdog.ProbeResult.Stopped, 1);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60), advance: (IntervalMilliseconds * 2) + 1);

        sut.Run();

        Assert.That(unresponsiveCalls, Is.Zero);
    }

    [Test]
    public void Run_UnresponsiveTimeoutBelowOneMillisecond_TickAdvanceOfOneMillisecondIsNotTreatedAsSleep() {
        Enqueue(UiThreadWatchdog.ProbeResult.Responded, 1);
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 1);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromTicks(5000), advance: 1);

        sut.Run();

        Assert.That(unresponsiveCalls, Is.EqualTo(1));
    }

    [Test]
    public void Run_DebuggerAttached_DoesNotTriggerAndDoesNotProbe() {
        debuggerAttached = true;
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 30);
        int rounds = 0;
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60), waitForStop: _ => ++rounds >= 30);

        sut.Run();

        using (Assert.EnterMultipleScope()) {
            Assert.That(unresponsiveCalls, Is.Zero);
            Assert.That(probeCalls, Is.Zero);
            Assert.That(rounds, Is.EqualTo(30));
        }
    }

    [Test]
    public void Run_DebuggerAttachedMidway_ResetsCount() {
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 11);
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 11);
        Enqueue(UiThreadWatchdog.ProbeResult.Stopped, 1);
        int rounds = 0;
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60), waitForStop: _ => {
            rounds++;
            debuggerAttached = rounds == 11;
            return false;
        });

        sut.Run();

        Assert.That(unresponsiveCalls, Is.Zero);
    }

    [Test]
    public void Run_StoppedReported_EndsWithoutCallingOnUnresponsive() {
        Enqueue(UiThreadWatchdog.ProbeResult.Responded, 2);
        Enqueue(UiThreadWatchdog.ProbeResult.Stopped, 1);
        Enqueue(UiThreadWatchdog.ProbeResult.Unresponsive, 30);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60));

        sut.Run();

        using (Assert.EnterMultipleScope()) {
            Assert.That(unresponsiveCalls, Is.Zero);
            Assert.That(probeCalls, Is.EqualTo(3));
        }
    }

    [Test]
    public void Run_WaitForStopReturnsTrue_EndsLoop() {
        Enqueue(UiThreadWatchdog.ProbeResult.Responded, 5);
        UiThreadWatchdog sut = CreateSut(TimeSpan.FromSeconds(60), waitForStop: _ => true);

        sut.Run();

        using (Assert.EnterMultipleScope()) {
            Assert.That(probeCalls, Is.EqualTo(1));
            Assert.That(unresponsiveCalls, Is.Zero);
        }
    }

    [Test]
    public void Start_ProbeThrows_LogsErrorAndStopsWithoutThrowing() {
        UiThreadWatchdog sut = new(
            () => throw new InvalidOperationException("probe failed"),
            () => unresponsiveCalls++,
            TimeSpan.FromSeconds(60),
            logger,
            () => false,
            () => 0,
            _ => false
        );

        sut.Start();
        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(unresponsiveCalls, Is.Zero);
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4912 }));
            Assert.That(logger.Entries[0].Exception, Is.InstanceOf<InvalidOperationException>());
        }
    }

    [Test]
    public void Start_ThenDispose_StopsBlockedLoopQuickly() {
        UiThreadWatchdog sut = new(
            () => UiThreadWatchdog.ProbeResult.Responded,
            () => unresponsiveCalls++,
            TimeSpan.FromSeconds(60),
            logger
        );
        sut.Start();

        System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)));
            Assert.That(unresponsiveCalls, Is.Zero);
        }
    }

    [Test]
    public void Start_AfterDispose_DoesNotStartThread() {
        int probes = 0;
        UiThreadWatchdog sut = new(
            () => {
                probes++;
                return UiThreadWatchdog.ProbeResult.Responded;
            },
            () => unresponsiveCalls++,
            TimeSpan.FromSeconds(60),
            logger
        );
        sut.Dispose();

        sut.Start();
        Thread.Sleep(100);

        Assert.That(probes, Is.Zero);
    }

    [Test]
    public void Dispose_CalledTwice_DoesNotThrow() {
        UiThreadWatchdog sut = new(() => UiThreadWatchdog.ProbeResult.Responded, () => { }, TimeSpan.FromSeconds(60), logger);

        sut.Dispose();

        Assert.DoesNotThrow(sut.Dispose);
    }

    [Test]
    public void Constructor_NonPositiveTimeout_ThrowsArgumentOutOfRangeException() {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new UiThreadWatchdog(
            () => UiThreadWatchdog.ProbeResult.Responded,
            () => { },
            TimeSpan.Zero,
            logger
        ));
    }

    [Test]
    public void Constructor_NullArguments_ThrowsArgumentNullException() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => _ = new UiThreadWatchdog(null!, () => { }, TimeSpan.FromSeconds(1), logger));
            Assert.Throws<ArgumentNullException>(() => _ = new UiThreadWatchdog(() => UiThreadWatchdog.ProbeResult.Responded, null!, TimeSpan.FromSeconds(1), logger));
            Assert.Throws<ArgumentNullException>(() => _ = new UiThreadWatchdog(() => UiThreadWatchdog.ProbeResult.Responded, () => { }, TimeSpan.FromSeconds(1), null!));
        }
    }

    [Test]
    public void CreateDispatcherProbe_BusyDispatcher_ReportsUnresponsiveThenRespondedAfterItDrains() {
        using ManualResetEventSlim ready = new(false);
        using ManualResetEventSlim release = new(false);
        Dispatcher? dispatcher = null;
        Thread thread = new(() => {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.That(ready.Wait(TimeSpan.FromSeconds(5)), Is.True);
        try {
            using ManualResetEventSlim blocked = new(false);
            _ = dispatcher!.BeginInvoke(DispatcherPriority.Normal, new Action(() => {
                blocked.Set();
                release.Wait(TimeSpan.FromSeconds(10));
            }));
            Assert.That(blocked.Wait(TimeSpan.FromSeconds(5)), Is.True);
            Func<UiThreadWatchdog.ProbeResult> probe = UiThreadWatchdog.CreateDispatcherProbe(dispatcher);

            UiThreadWatchdog.ProbeResult first = probe();
            UiThreadWatchdog.ProbeResult whileBlocked = probe();
            release.Set();
            _ = dispatcher.Invoke(() => 0, DispatcherPriority.Background);
            UiThreadWatchdog.ProbeResult afterDrain = probe();

            using (Assert.EnterMultipleScope()) {
                Assert.That(first, Is.EqualTo(UiThreadWatchdog.ProbeResult.Responded));
                Assert.That(whileBlocked, Is.EqualTo(UiThreadWatchdog.ProbeResult.Unresponsive));
                Assert.That(afterDrain, Is.EqualTo(UiThreadWatchdog.ProbeResult.Responded));
            }
        } finally {
            release.Set();
            dispatcher!.InvokeShutdown();
            thread.Join(TimeSpan.FromSeconds(5));
        }
    }

    [Test]
    public void CreateDispatcherProbe_ShutdownStarted_ReportsStopped() {
        using ManualResetEventSlim ready = new(false);
        Dispatcher? dispatcher = null;
        Thread thread = new(() => {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.That(ready.Wait(TimeSpan.FromSeconds(5)), Is.True);
        Func<UiThreadWatchdog.ProbeResult> probe = UiThreadWatchdog.CreateDispatcherProbe(dispatcher!);
        dispatcher!.InvokeShutdown();
        thread.Join(TimeSpan.FromSeconds(5));

        Assert.That(probe(), Is.EqualTo(UiThreadWatchdog.ProbeResult.Stopped));
    }

    private void Enqueue(UiThreadWatchdog.ProbeResult result, int count) {
        for (int index = 0; index < count; index++) {
            results.Enqueue(result);
        }
    }

    private UiThreadWatchdog CreateSut(TimeSpan timeout, long advance = IntervalMilliseconds, Func<TimeSpan, bool>? waitForStop = null) {
        return new UiThreadWatchdog(
            () => {
                probeCalls++;
                onProbe?.Invoke(probeCalls);
                return results.Count > 0 ? results.Dequeue() : UiThreadWatchdog.ProbeResult.Stopped;
            },
            () => unresponsiveCalls++,
            timeout,
            logger,
            () => debuggerAttached,
            () => tick,
            duration => {
                waits.Add(duration);
                tick += advance;
                return waitForStop?.Invoke(duration) ?? false;
            }
        );
    }
}
