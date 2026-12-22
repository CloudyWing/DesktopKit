using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Closing;

[TestFixture]
public sealed class CloseCoordinatorBusyCoordinatorTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private FakeTimeProvider time = null!;
    private ListLogger<CloseCoordinatorBusyCoordinatorTests> logger = null!;
    private FakeSurface surface = null!;
    private WindowCloseOptions options = null!;
    private BusyCoordinator coordinator = null!;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        logger = new ListLogger<CloseCoordinatorBusyCoordinatorTests>();
        surface = new FakeSurface();
        coordinator = new BusyCoordinator();
        options = new WindowCloseOptions { BusyCoordinator = coordinator };
    }

    [Test]
    public void Constructor_Default_BusyCoordinatorNullAndCancelActiveOperationsTrue() {
        WindowCloseOptions sut = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.BusyCoordinator, Is.Null);
            Assert.That(sut.CancelActiveOperationsOnClose, Is.True);
        }
    }

    [Test]
    public async Task OnClosing_BusyCoordinatorSetNoShutdown_CancelsStopsAcceptingAndClosesAfterIdleAsync() {
        CloseCoordinator sut = CreateSut();
        IOperationLease lease = await coordinator.BeginOperationAsync();

        ClosingAction first = sut.OnClosing();
        bool acceptingRightAfter = coordinator.IsAccepting;
        int closeCallsWhileBusy = surface.RequestCloseCalls;
        await lease.DisposeAsync();
        await surface.CloseRequested.WaitAsync(WaitLimit);
        ClosingAction second = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(acceptingRightAfter, Is.False);
            Assert.That(closeCallsWhileBusy, Is.EqualTo(0));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(1));
            Assert.That(second, Is.EqualTo(ClosingAction.AllowClose));
        }
    }

    [Test]
    public async Task OnClosing_NoActiveOperations_ClosesWithoutWaitingAsync() {
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();
        await surface.CloseRequested.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task OnClosing_BusyCoordinatorAndShutdown_RunsShutdownOnlyAfterIdleAsync() {
        List<string> events = [];
        options.ShutdownAsync = _ => {
            lock (events) {
                events.Add("shutdown");
            }

            return Task.CompletedTask;
        };
        CloseCoordinator sut = CreateSut();
        IOperationLease lease = await coordinator.BeginOperationAsync();

        sut.OnClosing();
        int shutdownsWhileBusy;
        lock (events) {
            shutdownsWhileBusy = events.Count;
            events.Add("idle");
        }

        await lease.DisposeAsync();
        await surface.CloseRequested.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(shutdownsWhileBusy, Is.EqualTo(0));
            Assert.That(events, Is.EqualTo(new[] { "idle", "shutdown" }));
        }
    }

    [Test]
    public async Task OnClosing_WaitForIdleTimesOut_ResumesAcceptingRestoresWindowAndNotifiesTimedOutAsync() {
        CloseCoordinator sut = CreateSut();
        IOperationLease lease = await coordinator.BeginOperationAsync();

        sut.OnClosing();
        time.Advance(options.ShutdownTimeout);
        await surface.NoticeShownTask.WaitAsync(WaitLimit);
        bool acceptingAfterRestore = coordinator.IsAccepting;
        ClosingAction again = sut.OnClosing();
        bool acceptingAfterRetry = coordinator.IsAccepting;

        using (Assert.EnterMultipleScope()) {
            Assert.That(acceptingAfterRestore, Is.True);
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownTimedOutMessage }));
            Assert.That(again, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(acceptingAfterRetry, Is.False);
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(0));
        }

        await lease.DisposeAsync();
    }

    [Test]
    public async Task OnClosing_ShutdownAsyncThrowsAfterIdle_ResumesAcceptingAndNotifiesFailedAsync() {
        options.ShutdownAsync = _ => throw new InvalidOperationException("boom");
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        await surface.NoticeShownTask.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.IsAccepting, Is.True);
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(0));
        }
    }

    [Test]
    public async Task OnClosing_CancelActiveOperationsDefault_CancelsLeaseTokenAsync() {
        CloseCoordinator sut = CreateSut();
        IOperationLease lease = await coordinator.BeginOperationAsync();

        sut.OnClosing();
        bool isCancelled = lease.CancellationToken.IsCancellationRequested;
        await lease.DisposeAsync();
        await surface.CloseRequested.WaitAsync(WaitLimit);

        Assert.That(isCancelled, Is.True);
    }

    [Test]
    public async Task OnClosing_CancelActiveOperationsFalse_DoesNotCancelLeaseTokenAsync() {
        options.CancelActiveOperationsOnClose = false;
        CloseCoordinator sut = CreateSut();
        IOperationLease lease = await coordinator.BeginOperationAsync();

        sut.OnClosing();
        bool isCancelled = lease.CancellationToken.IsCancellationRequested;
        await lease.DisposeAsync();
        await surface.CloseRequested.WaitAsync(WaitLimit);

        Assert.That(isCancelled, Is.False);
    }

    [Test]
    public async Task OnClosing_AfterResume_NewOperationCanBeginAsync() {
        options.ShutdownAsync = _ => throw new InvalidOperationException("boom");
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();
        await surface.NoticeShownTask.WaitAsync(WaitLimit);

        await using IOperationLease lease = await coordinator.BeginOperationAsync();

        Assert.That(lease.CancellationToken.IsCancellationRequested, Is.False);
    }

    [Test]
    public void RequestExit_WithBusyCoordinator_UsesSameSequence() {
        IBusyCoordinator substitute = Substitute.For<IBusyCoordinator>();
        TaskCompletionSource never = new();
        substitute.WaitForIdleAsync(Arg.Any<CancellationToken>()).Returns(never.Task);
        options.BusyCoordinator = substitute;
        options.Behavior = CloseBehavior.MinimizeToTray;
        CloseCoordinator sut = new(surface, () => true, options, time, logger);

        sut.RequestExit();
        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.HideCalls, Is.EqualTo(0));
            substitute.Received(1).StopAccepting(new StopAcceptingOptions { CancelActiveOperations = true });
        }
    }

    [Test]
    public void OnClosing_CloseInProgressSecondCall_ReturnsCancelAndIgnoreWithoutSecondStop() {
        IBusyCoordinator substitute = Substitute.For<IBusyCoordinator>();
        TaskCompletionSource never = new();
        substitute.WaitForIdleAsync(Arg.Any<CancellationToken>()).Returns(never.Task);
        options.BusyCoordinator = substitute;
        CloseCoordinator sut = CreateSut();

        ClosingAction first = sut.OnClosing();
        ClosingAction second = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(second, Is.EqualTo(ClosingAction.CancelAndIgnore));
            substitute.Received(1).StopAccepting(Arg.Any<StopAcceptingOptions?>());
        }
    }

    [Test]
    public void OnClosing_BusyCoordinatorNullAndNoShutdown_ReturnsAllowClose() {
        options.BusyCoordinator = null;
        CloseCoordinator sut = CreateSut();

        Assert.That(sut.OnClosing(), Is.EqualTo(ClosingAction.AllowClose));
    }

    [Test]
    public void OnClosing_MinimizeToTray_DoesNotStopAccepting() {
        IBusyCoordinator substitute = Substitute.For<IBusyCoordinator>();
        options.BusyCoordinator = substitute;
        options.Behavior = CloseBehavior.MinimizeToTray;
        CloseCoordinator sut = new(surface, () => true, options, time, logger);

        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.HideCalls, Is.EqualTo(1));
            substitute.DidNotReceive().StopAccepting(Arg.Any<StopAcceptingOptions?>());
        }
    }

    [Test]
    public void OnClosing_StopAcceptingThrows_TreatedAsFailureAndResumeAttempted() {
        IBusyCoordinator substitute = Substitute.For<IBusyCoordinator>();
        substitute.When(target => target.StopAccepting(Arg.Any<StopAcceptingOptions?>())).Throw(new InvalidOperationException("boom"));
        options.BusyCoordinator = substitute;
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
            substitute.Received(1).ResumeAccepting();
        }
    }

    [Test]
    public void OnClosing_ResumeAcceptingThrows_StillRestoresWindowAndLogsWarning() {
        IBusyCoordinator substitute = Substitute.For<IBusyCoordinator>();
        substitute.When(target => target.ResumeAccepting()).Throw(new InvalidOperationException("boom"));
        options.BusyCoordinator = substitute;
        options.ShutdownAsync = _ => throw new InvalidOperationException("failed");
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Warning).Any(entry => entry.EventId.Id == 4409 && entry.Exception is not null), Is.True);
        }
    }

    [Test]
    public void OnClosing_RestoreResumesAccepting_ClosingDuringResumeIsStillIgnored() {
        IBusyCoordinator substitute = Substitute.For<IBusyCoordinator>();
        options.BusyCoordinator = substitute;
        options.ShutdownAsync = _ => throw new InvalidOperationException("failed");
        CloseCoordinator sut = CreateSut();
        ClosingAction? closingDuringResume = null;
        int resumeCalls = 0;

        // 修正前的順序下，恢復期間的關閉會再啟動一次關閉流程而重入，這裡限制只重入一次，使失敗以斷言呈現。
        substitute.When(target => target.ResumeAccepting()).Do(_ => {
            if (++resumeCalls == 1) {
                closingDuringResume = sut.OnClosing();
            }
        });

        sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(closingDuringResume, Is.EqualTo(ClosingAction.CancelAndIgnore));
            substitute.Received(1).StopAccepting(Arg.Any<StopAcceptingOptions?>());
            substitute.Received(1).ResumeAccepting();
        }
    }

    [Test]
    public void OnClosing_BusyCoordinatorReplacedDuringShutdown_ResumesTheInstanceThatStoppedAccepting() {
        IBusyCoordinator original = Substitute.For<IBusyCoordinator>();
        IBusyCoordinator replacement = Substitute.For<IBusyCoordinator>();
        options.BusyCoordinator = original;
        options.ShutdownAsync = _ => {
            options.BusyCoordinator = replacement;
            throw new InvalidOperationException("failed");
        };
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            original.Received(1).ResumeAccepting();
            replacement.DidNotReceive().ResumeAccepting();
        }
    }

    private CloseCoordinator CreateSut() {
        return new CloseCoordinator(surface, () => true, options, time, logger);
    }

    private sealed class FakeSurface : ICloseSurface {
        public int HideCalls { get; private set; }

        public int ShowCalls { get; private set; }

        public int RequestCloseCalls { get; private set; }

        public List<string> Notices { get; } = [];

        public TaskCompletionSource NoticeShown { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task NoticeShownTask => NoticeShown.Task;

        public TaskCompletionSource CloseRequestedSource { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task CloseRequested => CloseRequestedSource.Task;

        public void Post(Action action) {
            action();
        }

        public void Hide() {
            HideCalls++;
        }

        public void Show() {
            ShowCalls++;
        }

        public void RequestClose() {
            RequestCloseCalls++;
            CloseRequestedSource.TrySetResult();
        }

        public void ShowNotice(string message, string? title) {
            Notices.Add(message);
            NoticeShown.TrySetResult();
        }
    }
}
