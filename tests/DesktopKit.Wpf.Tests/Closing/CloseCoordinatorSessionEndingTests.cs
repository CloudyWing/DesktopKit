using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Closing;

[TestFixture]
public sealed class CloseCoordinatorSessionEndingTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SessionTimeout = TimeSpan.FromSeconds(4);

    private FakeTimeProvider time = null!;
    private ListLogger<CloseCoordinatorSessionEndingTests> logger = null!;
    private FakeSurface surface = null!;
    private WindowCloseOptions options = null!;
    private BusyCoordinator busy = null!;
    private int shutdownCalls;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        logger = new ListLogger<CloseCoordinatorSessionEndingTests>();
        surface = new FakeSurface();
        busy = new BusyCoordinator();
        shutdownCalls = 0;
        options = new WindowCloseOptions {
            BusyCoordinator = busy,
            SessionEndingShutdownTimeout = SessionTimeout,
            ShutdownAsync = _ => {
                shutdownCalls++;
                return Task.CompletedTask;
            }
        };
    }

    [Test]
    public void SessionEndingShutdownTimeout_Default_IsNull() {
        Assert.That(new WindowCloseOptions().SessionEndingShutdownTimeout, Is.Null);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_NonPositiveSessionEndingTimeout_ThrowsArgumentOutOfRangeException(int milliseconds) {
        options.SessionEndingShutdownTimeout = TimeSpan.FromMilliseconds(milliseconds);

        Assert.That(
            () => CreateSut(),
            Throws.TypeOf<ArgumentOutOfRangeException>()
                .With.Property(nameof(ArgumentException.ParamName)).EqualTo(nameof(WindowCloseOptions.SessionEndingShutdownTimeout))
        );
    }

    [Test]
    public async Task EndSessionAsync_TimeoutAboveTimerLimit_WaitsForShutdownAsync() {
        options.SessionEndingShutdownTimeout = TimeSpan.MaxValue;
        CloseCoordinator sut = CreateSut();

        await sut.EndSessionAsync().WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(shutdownCalls, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error), Is.Empty);
        }
    }

    [Test]
    public void EndSessionAsync_TimeoutNull_DoesNotIntervene() {
        options.SessionEndingShutdownTimeout = null;
        CloseCoordinator sut = CreateSut();

        Task result = sut.EndSessionAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsCompleted, Is.True);
            Assert.That(shutdownCalls, Is.EqualTo(0));
            Assert.That(busy.IsAccepting, Is.True);
            Assert.That(sut.IsCloseInProgress, Is.False);
        }
    }

    [Test]
    public async Task EndSessionAsync_ActiveOperation_WaitsForOperationAndShutdownAsync() {
        CloseCoordinator sut = CreateSut();
        IOperationLease lease = await busy.BeginOperationAsync();

        Task result = sut.EndSessionAsync();
        bool completedWhileBusy = result.IsCompleted;
        bool acceptingWhileBusy = busy.IsAccepting;
        await lease.DisposeAsync();
        await result.WaitAsync(WaitLimit);
        ClosingAction closing = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(completedWhileBusy, Is.False);
            Assert.That(acceptingWhileBusy, Is.False);
            Assert.That(shutdownCalls, Is.EqualTo(1));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(0));
            Assert.That(closing, Is.EqualTo(ClosingAction.AllowClose));
        }
    }

    [Test]
    public async Task EndSessionAsync_ExceedsTimeout_AllowsCloseAndOnlyLogsAsync() {
        options.ShutdownAsync = _ => new TaskCompletionSource().Task;
        CloseCoordinator sut = CreateSut();

        Task result = sut.EndSessionAsync();
        time.Advance(SessionTimeout);
        await result.WaitAsync(WaitLimit);
        ClosingAction closing = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(closing, Is.EqualTo(ClosingAction.AllowClose));
            Assert.That(busy.IsAccepting, Is.False);
            AssertNoWindowOperations();
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4412), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task EndSessionAsync_ShutdownThrows_AllowsCloseAndOnlyLogsAsync() {
        options.ShutdownAsync = _ => throw new InvalidOperationException("boom");
        CloseCoordinator sut = CreateSut();

        await sut.EndSessionAsync().WaitAsync(WaitLimit);
        ClosingAction closing = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(closing, Is.EqualTo(ClosingAction.AllowClose));
            Assert.That(busy.IsAccepting, Is.False);
            AssertNoWindowOperations();
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4413), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task EndSessionAsync_BehaviorIsMinimizeToTray_GoesThroughExitFlowAsync() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        CloseCoordinator sut = CreateSut();

        await sut.EndSessionAsync().WaitAsync(WaitLimit);
        ClosingAction closing = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(shutdownCalls, Is.EqualTo(1));
            Assert.That(closing, Is.EqualTo(ClosingAction.AllowClose));
            AssertNoWindowOperations();
        }
    }

    [Test]
    public async Task EndSessionAsync_AfterCompletion_DoesNotRunShutdownAgainAsync() {
        CloseCoordinator sut = CreateSut();
        await sut.EndSessionAsync().WaitAsync(WaitLimit);

        await sut.EndSessionAsync().WaitAsync(WaitLimit);
        sut.OnClosing();

        Assert.That(shutdownCalls, Is.EqualTo(1));
    }

    [Test]
    public async Task EndSessionAsync_CloseInProgress_WaitsForSameFlowWithoutRequestingCloseAsync() {
        TaskCompletionSource running = new();
        options.ShutdownAsync = _ => {
            shutdownCalls++;
            return running.Task;
        };
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();

        Task result = sut.EndSessionAsync();
        bool completedWhileRunning = result.IsCompleted;
        running.SetResult();
        await result.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(completedWhileRunning, Is.False);
            Assert.That(shutdownCalls, Is.EqualTo(1));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(0));
            Assert.That(sut.OnClosing(), Is.EqualTo(ClosingAction.AllowClose));
        }
    }

    [Test]
    public async Task EndSessionAsync_InFlightFlowFails_DoesNotRestoreWindowAsync() {
        TaskCompletionSource running = new();
        options.ShutdownAsync = _ => running.Task;
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();

        Task result = sut.EndSessionAsync();
        running.SetException(new InvalidOperationException("boom"));
        await result.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            AssertNoWindowOperations();
            Assert.That(sut.OnClosing(), Is.EqualTo(ClosingAction.AllowClose));
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4413), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task EndSessionAsync_InFlightFlowOutlivesSessionTimeout_AllowsCloseAsync() {
        options.ShutdownAsync = _ => new TaskCompletionSource().Task;
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();

        Task result = sut.EndSessionAsync();
        time.Advance(SessionTimeout);
        await result.WaitAsync(WaitLimit);
        ClosingAction closing = sut.OnClosing();
        time.Advance(options.ShutdownTimeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(closing, Is.EqualTo(ClosingAction.AllowClose));
            AssertNoWindowOperations();
        }
    }

    [Test]
    public void EndSessionAsync_PendingRestore_DoesNotShowPrompt() {
        surface.DeferPosts = true;
        TaskCompletionSource running = new();
        int calls = 0;
        options.ShutdownAsync = _ => ++calls == 1 ? throw new InvalidOperationException("boom") : running.Task;
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();

        _ = sut.EndSessionAsync();
        surface.RunPostedActions();

        AssertNoWindowOperations();
    }

    [Test]
    public void EndSessionAsync_StopAcceptingThrows_AllowsCloseWithoutPrompt() {
        IBusyCoordinator substitute = Substitute.For<IBusyCoordinator>();
        substitute.When(target => target.StopAccepting(Arg.Any<StopAcceptingOptions?>())).Throw(new InvalidOperationException("boom"));
        options.BusyCoordinator = substitute;
        CloseCoordinator sut = CreateSut();

        Task result = sut.EndSessionAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.IsCompleted, Is.True);
            Assert.That(sut.OnClosing(), Is.EqualTo(ClosingAction.AllowClose));
            AssertNoWindowOperations();
        }
    }

    [Test]
    public async Task CancelSessionEnding_AfterShutdown_ResumesAcceptingAndAllowsNormalCloseAgainAsync() {
        CloseCoordinator sut = CreateSut();
        await sut.EndSessionAsync().WaitAsync(WaitLimit);

        sut.CancelSessionEnding();
        bool acceptingAfterCancel = busy.IsAccepting;
        bool exitingAfterCancel = sut.IsExitRequestedOrClosing;
        ClosingAction closing = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(acceptingAfterCancel, Is.True);
            Assert.That(exitingAfterCancel, Is.False);
            Assert.That(closing, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(shutdownCalls, Is.EqualTo(2));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task CancelSessionEnding_SessionFlowTimedOutAndFailsLater_IsIgnoredAsync() {
        TaskCompletionSource running = new(TaskCreationOptions.None);
        options.ShutdownAsync = _ => running.Task;
        CloseCoordinator sut = CreateSut();
        Task result = sut.EndSessionAsync();
        time.Advance(SessionTimeout);
        await result.WaitAsync(WaitLimit);

        sut.CancelSessionEnding();
        running.SetException(new InvalidOperationException("boom"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(busy.IsAccepting, Is.True);
            Assert.That(sut.IsCloseInProgress, Is.False);
            AssertNoWindowOperations();
        }
    }

    [Test]
    public async Task CancelSessionEnding_UserCloseCompletedDuringSessionEnding_ClosesWindowAsync() {
        TaskCompletionSource running = new(TaskCreationOptions.None);
        options.ShutdownAsync = _ => running.Task;
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();
        Task result = sut.EndSessionAsync();
        running.SetResult();
        await result.WaitAsync(WaitLimit);

        sut.CancelSessionEnding();

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(1));
            Assert.That(sut.OnClosing(), Is.EqualTo(ClosingAction.AllowClose));
            Assert.That(busy.IsAccepting, Is.False);
        }
    }

    [Test]
    public async Task CancelSessionEnding_UserCloseStillRunning_ContinuesUserCloseAsync() {
        TaskCompletionSource running = new(TaskCreationOptions.None);
        options.ShutdownAsync = _ => running.Task;
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();
        Task result = sut.EndSessionAsync();
        time.Advance(SessionTimeout);
        await result.WaitAsync(WaitLimit);

        sut.CancelSessionEnding();
        ClosingAction whileRunning = sut.OnClosing();
        bool acceptingWhileRunning = busy.IsAccepting;
        running.SetResult();

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileRunning, Is.EqualTo(ClosingAction.CancelAndIgnore));
            Assert.That(acceptingWhileRunning, Is.False);
            Assert.That(() => surface.RequestCloseCalls, Is.EqualTo(1).After(5000, 10));
            Assert.That(sut.OnClosing(), Is.EqualTo(ClosingAction.AllowClose));
        }
    }

    [Test]
    public async Task CancelSessionEnding_UserCloseFailedDuringSessionEnding_ResumesAcceptingAsync() {
        TaskCompletionSource running = new(TaskCreationOptions.None);
        options.ShutdownAsync = _ => running.Task;
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();
        Task result = sut.EndSessionAsync();
        running.SetException(new InvalidOperationException("boom"));
        await result.WaitAsync(WaitLimit);

        sut.CancelSessionEnding();

        using (Assert.EnterMultipleScope()) {
            Assert.That(busy.IsAccepting, Is.True);
            Assert.That(sut.IsExitRequestedOrClosing, Is.False);
            Assert.That(surface.RequestCloseCalls, Is.Zero);
        }
    }

    [Test]
    public async Task EndSessionAsync_ShutdownBlocksBeforeReturning_CountsBlockedTimeAsync() {
        options.ShutdownAsync = _ => {
            time.Advance(SessionTimeout / 2);
            return new TaskCompletionSource().Task;
        };
        CloseCoordinator sut = CreateSut();

        Task result = sut.EndSessionAsync();
        time.Advance(SessionTimeout / 2);

        await result.WaitAsync(WaitLimit);
        Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4412), Is.EqualTo(1));
    }

    [Test]
    public async Task CancelSessionEnding_CloseRequestedWhileWaiting_RequestsCloseAgainAsync() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        CloseCoordinator sut = await EndSessionWithActionWhileWaitingAsync(target => target.OnClosing());

        sut.CancelSessionEnding();
        int requestCloseCalls = surface.RequestCloseCalls;
        sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(requestCloseCalls, Is.EqualTo(1));
            Assert.That(surface.HideCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task CancelSessionEnding_ExitRequestedWhileWaiting_ExitsInsteadOfMinimizingAsync() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        CloseCoordinator sut = await EndSessionWithActionWhileWaitingAsync(target => target.RequestExit());
        int requestCloseCallsBefore = surface.RequestCloseCalls;

        sut.CancelSessionEnding();
        int requestCloseCalls = surface.RequestCloseCalls;
        sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(requestCloseCalls, Is.EqualTo(requestCloseCallsBefore + 1));
            Assert.That(surface.HideCalls, Is.Zero);
            Assert.That(busy.IsAccepting, Is.False);
        }
    }

    [Test]
    public async Task CancelSessionEnding_NothingToWaitFor_RestoresTrayBehaviorAsync() {
        options.BusyCoordinator = null;
        options.ShutdownAsync = null;
        options.Behavior = CloseBehavior.MinimizeToTray;
        CloseCoordinator sut = CreateSut();
        await sut.EndSessionAsync().WaitAsync(WaitLimit);
        ClosingAction duringSessionEnding = sut.OnClosing();

        sut.CancelSessionEnding();
        ClosingAction afterCancel = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(duringSessionEnding, Is.EqualTo(ClosingAction.AllowClose));
            Assert.That(afterCancel, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.HideCalls, Is.EqualTo(1));
        }
    }

    private async Task<CloseCoordinator> EndSessionWithActionWhileWaitingAsync(Action<CloseCoordinator> action) {
        TaskCompletionSource running = new(TaskCreationOptions.None);
        options.ShutdownAsync = _ => running.Task;
        CloseCoordinator sut = CreateSut();
        Task result = sut.EndSessionAsync();
        action(sut);
        running.SetResult();
        await result.WaitAsync(WaitLimit);
        return sut;
    }

    private void AssertNoWindowOperations() {
        Assert.That(surface.ShowCalls, Is.EqualTo(0));
        Assert.That(surface.Notices, Is.Empty);
        Assert.That(surface.RequestCloseCalls, Is.EqualTo(0));
        Assert.That(surface.HideCalls, Is.EqualTo(0));
    }

    private CloseCoordinator CreateSut() {
        return new CloseCoordinator(surface, () => true, options, time, logger);
    }

    private sealed class FakeSurface : ICloseSurface {
        public int HideCalls { get; private set; }

        public int ShowCalls { get; private set; }

        public int RequestCloseCalls { get; private set; }

        public List<string> Notices { get; } = [];

        public bool DeferPosts { get; set; }

        private Queue<Action> PostedActions { get; } = [];

        public void RunPostedActions() {
            while (PostedActions.Count > 0) {
                PostedActions.Dequeue()();
            }
        }

        public void Post(Action action) {
            if (DeferPosts) {
                PostedActions.Enqueue(action);
                return;
            }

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
        }

        public void ShowNotice(string message, string? title) {
            Notices.Add(message);
        }
    }
}
