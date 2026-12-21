using System.IO;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Recovery;

[TestFixture]
internal sealed class RenderFailureRecoveryTests {
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private string root = null!;
    private ListLogger<RenderFailureRecovery> logger = null!;
    private ListLogger<RenderFailureRestartHistory> historyLogger = null!;
    private RenderFailureRecoveryOptions options = null!;
    private string[] originalArguments = null!;
    private string? processPath;
    private string workingDirectory = null!;
    private RenderFailureShutdownState shutdownState;
    private bool? hiddenOrMinimized;
    private string startMinimizedArgument = null!;
    private Func<string, IReadOnlyList<string>, string, int> startBehavior = null!;
    private List<string> calls = null!;
    private List<(string FileName, IReadOnlyList<string> Arguments, string WorkingDirectory)> started = null!;
    private List<TimeSpan> sleeps = null!;
    private List<int> terminateCountAtSleep = null!;
    private int terminateCount;
    private ManualResetEventSlim terminated = null!;

    [SetUp]
    public void SetUp() {
        root = Path.Combine(Path.GetTempPath(), "DesktopKitRenderFailureRecovery-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        logger = new ListLogger<RenderFailureRecovery>();
        historyLogger = new ListLogger<RenderFailureRestartHistory>();
        options = new RenderFailureRecoveryOptions();
        originalArguments = ["--route=a"];
        processPath = @"C:\App\App.exe";
        workingDirectory = @"C:\Work";
        shutdownState = RenderFailureShutdownState.None;
        hiddenOrMinimized = false;
        startMinimizedArgument = "--start-minimized";
        calls = [];
        started = [];
        sleeps = [];
        terminateCountAtSleep = [];
        terminateCount = 0;
        terminated = new ManualResetEventSlim(false);
        startBehavior = (fileName, arguments, directory) => {
            started.Add((fileName, arguments, directory));
            calls.Add("start");
            return 9001;
        };
    }

    [TearDown]
    public void TearDown() {
        terminated.Dispose();
        if (Directory.Exists(root)) {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestCase(RenderFailureTrigger.Exception, "exception")]
    [TestCase(RenderFailureTrigger.Unresponsive, "unresponsive")]
    public void Restart_Normal_StartsOneProcessThenTerminatesOnce(RenderFailureTrigger trigger, string expectedTrigger) {
        RenderFailureRecovery sut = CreateSut();

        bool executed = sut.Restart(trigger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(executed, Is.True);
            Assert.That(calls, Is.EqualTo(new[] { "start", "terminate" }));
            Assert.That(started, Has.Count.EqualTo(1));
            Assert.That(started[0].FileName, Is.EqualTo(@"C:\App\App.exe"));
            Assert.That(started[0].WorkingDirectory, Is.EqualTo(@"C:\Work"));
            Assert.That(started[0].Arguments, Is.EqualTo(new[] {
                "--route=a",
                "--desktopkit-restart-after=4242",
                "--desktopkit-restart-trigger=" + expectedTrigger
            }));
            Assert.That(terminateCount, Is.EqualTo(1));
            Assert.That(sut.HasStarted, Is.True);
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4901, 4908 }));
            Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(logger.Entries[1].Message, Does.Contain("9001"));
        }
    }

    [Test]
    public void Restart_Normal_SavesNowToHistory() {
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(CreateHistory().LoadRecent(Now, TimeSpan.FromMinutes(10)), Is.EqualTo(new[] { Now }));
    }

    [Test]
    public void Restart_WindowHiddenOrMinimized_AppendsStartMinimizedLast() {
        hiddenOrMinimized = true;
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Unresponsive);

        Assert.That(started[0].Arguments, Is.EqualTo(new[] {
            "--route=a",
            "--desktopkit-restart-after=4242",
            "--desktopkit-restart-trigger=unresponsive",
            "--start-minimized"
        }));
    }

    [Test]
    public void Restart_WindowVisibleButOriginalHadStartMinimized_RemovesStartMinimized() {
        originalArguments = ["--start-minimized", "--route=a"];
        hiddenOrMinimized = false;
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(started[0].Arguments, Has.None.EqualTo("--start-minimized"));
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public void Restart_WindowStateUnknown_FollowsWhetherOriginalArgumentsHadStartMinimized(bool originalHasIt, bool expectedMinimized) {
        originalArguments = originalHasIt ? ["--start-minimized"] : ["--route=a"];
        hiddenOrMinimized = null;
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(started[0].Arguments.Contains("--start-minimized"), Is.EqualTo(expectedMinimized));
    }

    [Test]
    public void Restart_CustomStartMinimizedArgument_UsesCustomName() {
        startMinimizedArgument = "--tray";
        originalArguments = ["--tray", "--start-minimized"];
        hiddenOrMinimized = null;
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(started[0].Arguments, Is.EqualTo(new[] {
            "--start-minimized",
            "--desktopkit-restart-after=4242",
            "--desktopkit-restart-trigger=exception",
            "--tray"
        }));
    }

    [Test]
    public void Restart_BusyThenIdle_SleepsOneSecondPerPollBeforeStarting() {
        IBusyCoordinator coordinator = Substitute.For<IBusyCoordinator>();
        coordinator.IsBusy.Returns(true, true, true, false);
        RenderFailureRecovery sut = CreateSut();
        sut.SetBusyCoordinator(coordinator);

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sleeps, Is.EqualTo(Enumerable.Repeat(TimeSpan.FromSeconds(1), 3)));
            Assert.That(calls.Where(call => call != "sleep"), Is.EqualTo(new[] { "start", "terminate" }));
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Does.Not.Contain(4902));
        }
    }

    [Test]
    public void Restart_BusyUntilTimeout_StartsAnywayAndLogsTimeout() {
        IBusyCoordinator coordinator = Substitute.For<IBusyCoordinator>();
        coordinator.IsBusy.Returns(true);
        RenderFailureRecovery sut = CreateSut();
        sut.SetBusyCoordinator(coordinator);

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sleeps, Has.Count.EqualTo(120));
            Assert.That(TimeSpan.FromTicks(sleeps.Sum(sleep => sleep.Ticks)), Is.EqualTo(TimeSpan.FromMinutes(2)));
            Assert.That(started, Has.Count.EqualTo(1));
            Assert.That(terminateCount, Is.EqualTo(1));
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4901, 4902, 4908 }));
        }
    }

    [Test]
    public void Restart_ActiveOperationsTimeoutNotMultipleOfPoll_LastSleepIsTheRemainder() {
        options.ActiveOperationsTimeout = TimeSpan.FromSeconds(2.5);
        IBusyCoordinator coordinator = Substitute.For<IBusyCoordinator>();
        coordinator.IsBusy.Returns(true);
        RenderFailureRecovery sut = CreateSut();
        sut.SetBusyCoordinator(coordinator);

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(sleeps, Is.EqualTo(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0.5) }));
    }

    [Test]
    public void Restart_NoBusyCoordinator_DoesNotSleep() {
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(sleeps, Is.Empty);
    }

    [Test]
    public void Restart_BusyCoordinatorCleared_DoesNotSleep() {
        IBusyCoordinator coordinator = Substitute.For<IBusyCoordinator>();
        coordinator.IsBusy.Returns(true);
        RenderFailureRecovery sut = CreateSut();
        sut.SetBusyCoordinator(coordinator);
        sut.SetBusyCoordinator(null);

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(sleeps, Is.Empty);
    }

    [Test]
    public void Restart_IsBusyThrows_TreatedAsNotBusy() {
        IBusyCoordinator coordinator = Substitute.For<IBusyCoordinator>();
        coordinator.IsBusy.Returns(_ => throw new InvalidOperationException("broken"));
        RenderFailureRecovery sut = CreateSut();
        sut.SetBusyCoordinator(coordinator);

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sleeps, Is.Empty);
            Assert.That(started, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void Restart_StartProcessThrows_StillTerminatesAndLogsError() {
        startBehavior = (_, _, _) => throw new InvalidOperationException("cannot start");
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(terminateCount, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4909 }));
            Assert.That(logger.Of(LogLevel.Error)[0].Exception, Is.InstanceOf<InvalidOperationException>());
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Does.Not.Contain(4908));
        }
    }

    [Test]
    public void Restart_ProcessPathUnavailable_DoesNotStartButTerminatesAndLogsError() {
        processPath = null;
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Is.Empty);
            Assert.That(terminateCount, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4909 }));
        }
    }

    [Test]
    public void Restart_GetShutdownStateThrows_StillTerminatesAndLogsError() {
        RenderFailureRecovery sut = CreateSut(getShutdownState: () => throw new InvalidOperationException("broken"));

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Is.Empty);
            Assert.That(terminateCount, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4909 }));
        }
    }

    [Test]
    public void Restart_ThreeRestartsWithinWindow_DoesNotStartAndDoesNotChangeHistory() {
        CreateHistory().Save([Now.AddMinutes(-9), Now.AddMinutes(-5)], Now.AddMinutes(-1));
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Unresponsive);

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Is.Empty);
            Assert.That(terminateCount, Is.EqualTo(1));
            Assert.That(CreateHistory().LoadRecent(Now, TimeSpan.FromMinutes(10)), Has.Count.EqualTo(3));
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4901, 4905 }));
        }
    }

    [Test]
    public void Restart_TwoRestartsWithinWindow_StillStartsAndRecordsThird() {
        CreateHistory().Save([Now.AddMinutes(-5)], Now.AddMinutes(-1));
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Has.Count.EqualTo(1));
            Assert.That(CreateHistory().LoadRecent(Now, TimeSpan.FromMinutes(10)), Has.Count.EqualTo(3));
        }
    }

    [Test]
    public void Restart_OldRestartsOutsideWindow_DoNotCountTowardsLimit() {
        CreateHistory().Save([Now.AddMinutes(-60), Now.AddMinutes(-30)], Now.AddMinutes(-11));
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(started, Has.Count.EqualTo(1));
    }

    [Test]
    public void Restart_RestartsLaterThanNow_DoNotCountTowardsLimit() {
        CreateHistory().Save([Now.AddMinutes(5), Now.AddMinutes(6)], Now.AddMinutes(7));
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(started, Has.Count.EqualTo(1));
    }

    [Test]
    public void Restart_ConfiguredMaxRestartsAndWindow_AreUsed() {
        options.MaxRestarts = 1;
        options.RestartWindow = TimeSpan.FromMinutes(1);
        CreateHistory().Save([], Now.AddSeconds(-30));
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Is.Empty);
            Assert.That(logger.Entries.Single(entry => entry.EventId.Id == 4905).Message, Does.Contain("1"));
        }
    }

    [Test]
    public void Restart_OptionsChangedAfterConstruction_DoesNotAffectEngine() {
        options.MaxRestarts = 1;
        CreateHistory().Save([], Now.AddMinutes(-1));
        RenderFailureRecovery sut = CreateSut();
        options.MaxRestarts = 10;

        sut.Restart(RenderFailureTrigger.Exception);

        Assert.That(started, Is.Empty);
    }

    [Test]
    public void Restart_HistoryWriteFails_StillStartsProcess() {
        string blocker = Path.Combine(root, "blocker");
        File.WriteAllText(blocker, "x");
        RenderFailureRestartHistory history = new(new AtomicFileStore(blocker), historyLogger);
        RenderFailureRecovery sut = CreateSut(history: history);

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Has.Count.EqualTo(1));
            Assert.That(terminateCount, Is.EqualTo(1));
            Assert.That(historyLogger.Entries.Select(entry => entry.EventId.Id), Does.Contain(4907));
        }
    }

    [Test]
    public void Restart_ExitRequested_OnlyTerminatesWithoutRecordingHistory() {
        shutdownState = RenderFailureShutdownState.ExitRequested;
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Is.Empty);
            Assert.That(terminateCount, Is.EqualTo(1));
            Assert.That(CreateHistory().LoadRecent(Now, TimeSpan.FromMinutes(10)), Is.Empty);
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4901, 4904 }));
        }
    }

    [Test]
    public void Restart_ExitRequestedWhileWaitingForOperations_DoesNotStart() {
        IBusyCoordinator coordinator = Substitute.For<IBusyCoordinator>();
        coordinator.IsBusy.Returns(true, false);
        RenderFailureRecovery sut = CreateSut(sleep: _ => shutdownState = RenderFailureShutdownState.ExitRequested);
        sut.SetBusyCoordinator(coordinator);

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Is.Empty);
            Assert.That(terminateCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Restart_Exiting_DoesNotStartAndTerminatesOnlyAfterSixtySeconds() {
        shutdownState = RenderFailureShutdownState.Exiting;
        RenderFailureRecovery sut = CreateSut();

        sut.Restart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(started, Is.Empty);
            Assert.That(sleeps, Has.Count.EqualTo(60));
            Assert.That(TimeSpan.FromTicks(sleeps.Sum(sleep => sleep.Ticks)), Is.EqualTo(RenderFailureRecovery.ExitingGraceTimeout));
            Assert.That(terminateCountAtSleep, Has.All.Zero);
            Assert.That(terminateCount, Is.EqualTo(1));
            Assert.That(CreateHistory().LoadRecent(Now, TimeSpan.FromMinutes(10)), Is.Empty);
            Assert.That(logger.Entries.Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4901, 4903 }));
        }
    }

    [Test]
    public void Restart_SecondCall_ReturnsFalseAndStartsNothingMore() {
        RenderFailureRecovery sut = CreateSut();
        sut.Restart(RenderFailureTrigger.Exception);

        bool second = sut.Restart(RenderFailureTrigger.Unresponsive);

        using (Assert.EnterMultipleScope()) {
            Assert.That(second, Is.False);
            Assert.That(started, Has.Count.EqualTo(1));
            Assert.That(terminateCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void RequestRestart_Armed_RunsRestartOnBackgroundThreadOnce() {
        int? restartThreadId = null;
        startBehavior = (_, _, _) => {
            restartThreadId = Environment.CurrentManagedThreadId;
            calls.Add("start");
            return 9001;
        };
        RenderFailureRecovery sut = CreateSut(terminate: () => terminated.Set());

        sut.RequestRestart(RenderFailureTrigger.Unresponsive);
        sut.RequestRestart(RenderFailureTrigger.Exception);
        bool completed = terminated.Wait(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(completed, Is.True);
            Assert.That(sut.HasStarted, Is.True);
            Assert.That(restartThreadId, Is.Not.Null.And.Not.EqualTo(Environment.CurrentManagedThreadId));
            Assert.That(calls.Count(call => call == "start"), Is.EqualTo(1));
        }
    }

    [Test]
    public void RequestRestart_Disarmed_DoesNothing() {
        RenderFailureRecovery sut = CreateSut();
        sut.Disarm();

        sut.RequestRestart(RenderFailureTrigger.Exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.HasStarted, Is.False);
            Assert.That(started, Is.Empty);
            Assert.That(terminateCount, Is.Zero);
        }
    }

    [Test]
    public void RequestRestart_AfterRestartAlreadyStarted_DoesNothing() {
        RenderFailureRecovery sut = CreateSut();
        sut.Restart(RenderFailureTrigger.Exception);
        calls.Clear();

        sut.RequestRestart(RenderFailureTrigger.Exception);

        Assert.That(calls, Is.Empty);
    }

    [Test]
    public void Constructor_NullArguments_ThrowsArgumentNullException() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => _ = new RenderFailureRecovery(
                null!,
                logger,
                originalArguments,
                processPath,
                4242,
                workingDirectory,
                CreateHistory(),
                () => shutdownState,
                () => hiddenOrMinimized,
                () => startMinimizedArgument,
                () => Now,
                _ => { },
                (_, _, _) => 0,
                () => { }
            ));
            Assert.Throws<ArgumentNullException>(() => _ = new RenderFailureRecovery(
                options,
                logger,
                originalArguments,
                processPath,
                4242,
                workingDirectory,
                CreateHistory(),
                () => shutdownState,
                () => hiddenOrMinimized,
                () => startMinimizedArgument,
                () => Now,
                _ => { },
                (_, _, _) => 0,
                null!
            ));
        }
    }

    private RenderFailureRestartHistory CreateHistory() {
        return new RenderFailureRestartHistory(new AtomicFileStore(root), historyLogger);
    }

    private RenderFailureRecovery CreateSut(
        RenderFailureRecoveryOptions? options = null,
        RenderFailureRestartHistory? history = null,
        Func<RenderFailureShutdownState>? getShutdownState = null,
        Action<TimeSpan>? sleep = null,
        Action? terminate = null
    ) {
        return new RenderFailureRecovery(
            options ?? this.options,
            logger,
            originalArguments,
            processPath,
            4242,
            workingDirectory,
            history ?? CreateHistory(),
            getShutdownState ?? (() => shutdownState),
            () => hiddenOrMinimized,
            () => startMinimizedArgument,
            () => Now,
            sleep ?? (duration => {
                sleeps.Add(duration);
                terminateCountAtSleep.Add(terminateCount);
                calls.Add("sleep");
            }),
            (fileName, arguments, directory) => startBehavior(fileName, arguments, directory),
            terminate ?? (() => {
                terminateCount++;
                calls.Add("terminate");
            })
        );
    }
}
