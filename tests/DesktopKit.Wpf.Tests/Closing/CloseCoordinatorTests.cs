using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Closing;

[TestFixture]
public sealed class CloseCoordinatorTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private FakeTimeProvider time = null!;
    private ListLogger<CloseCoordinatorTests> logger = null!;
    private FakeSurface surface = null!;
    private WindowCloseOptions options = null!;
    private Func<bool>? tryShowTray;
    private int shutdownCalls;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        logger = new ListLogger<CloseCoordinatorTests>();
        surface = new FakeSurface();
        options = new WindowCloseOptions();
        tryShowTray = () => true;
        shutdownCalls = 0;
    }

    [Test]
    public void OnClosing_ExitWithoutShutdown_ReturnsAllowClose() {
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();

        Assert.That(result, Is.EqualTo(ClosingAction.AllowClose));
    }

    [Test]
    public void OnClosing_ExitWithShutdown_CancelsRunsShutdownOnceThenAllowsNextClose() {
        options.ShutdownAsync = CompletedShutdown;
        CloseCoordinator sut = CreateSut();

        ClosingAction first = sut.OnClosing();
        ClosingAction second = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(shutdownCalls, Is.EqualTo(1));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(1));
            Assert.That(second, Is.EqualTo(ClosingAction.AllowClose));
        }
    }

    [Test]
    public void OnClosing_MinimizeToTrayAndTrayShown_CancelsAndHidesWithoutShutdown() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        options.ShutdownAsync = CompletedShutdown;
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.HideCalls, Is.EqualTo(1));
            Assert.That(shutdownCalls, Is.EqualTo(0));
        }
    }

    [Test]
    public void OnClosing_BehaviorProviderChangesBetweenCalls_FollowsProviderEachTime() {
        Queue<CloseBehavior> behaviors = new([CloseBehavior.MinimizeToTray, CloseBehavior.Exit]);
        options.BehaviorProvider = behaviors.Dequeue;
        options.ShutdownAsync = CompletedShutdown;
        CloseCoordinator sut = CreateSut();

        ClosingAction first = sut.OnClosing();
        ClosingAction second = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.HideCalls, Is.EqualTo(1));
            Assert.That(second, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(shutdownCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public void RequestExit_BehaviorIsMinimizeToTray_GoesThroughExitFlow() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        options.ShutdownAsync = CompletedShutdown;
        CloseCoordinator sut = CreateSut();

        sut.RequestExit();
        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.HideCalls, Is.EqualTo(0));
            Assert.That(shutdownCalls, Is.EqualTo(1));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task OnClosing_ShutdownExceedsTimeout_ShowsWindowNotifiesTimeoutAndAllowsRetryAsync() {
        options.ShutdownTimeout = TimeSpan.FromSeconds(30);
        options.ShutdownAsync = token => {
            shutdownCalls++;
            return Task.Delay(Timeout.InfiniteTimeSpan, token);
        };
        CloseCoordinator sut = CreateSut();

        ClosingAction first = sut.OnClosing();
        time.Advance(TimeSpan.FromSeconds(30));
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);
        ClosingAction retry = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownTimedOutMessage }));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(0));
            Assert.That(retry, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(shutdownCalls, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task OnClosing_ShutdownIgnoresCancellation_StillRestoresWindowAfterTimeoutAsync() {
        options.ShutdownTimeout = TimeSpan.FromSeconds(30);
        options.ShutdownAsync = _ => new TaskCompletionSource().Task;
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        time.Advance(TimeSpan.FromSeconds(30));
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownTimedOutMessage }));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(0));
        }
    }

    [Test]
    public async Task OnClosing_ShutdownThrows_ShowsWindowNotifiesFailureAndLogsOneErrorAsync() {
        options.ShutdownAsync = _ => Task.FromException(new InvalidOperationException("boom"));
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(0));
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task OnClosing_ShutdownCancelsItselfWithoutTimeout_NotifiesFailureNotTimeoutAsync() {
        options.ShutdownAsync = _ => Task.FromCanceled(new CancellationToken(true));
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(1));
            Assert.That(logger.Entries.Any(entry => entry.EventId.Id == 4405), Is.False);
        }
    }

    [Test]
    public async Task OnClosing_ShutdownThrowsTimeoutExceptionBeforeDeadline_NotifiesFailureNotTimeoutAsync() {
        options.ShutdownAsync = _ => Task.FromException(new TimeoutException("app"));
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
            Assert.That(logger.Entries.Any(entry => entry.EventId.Id == 4405), Is.False);
        }
    }

    [Test]
    public async Task OnClosing_ShutdownTimeoutExceedsTimerLimit_NotifiesFailureAndAllowsRetryAsync() {
        options.ShutdownTimeout = TimeSpan.MaxValue;
        options.ShutdownAsync = CompletedShutdown;
        CloseCoordinator sut = CreateSut();

        ClosingAction first = sut.OnClosing();
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);
        string[] notices = [.. surface.Notices];
        int errorCount = logger.Of(LogLevel.Error).Count;
        ClosingAction retry = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
            Assert.That(errorCount, Is.EqualTo(1));
            Assert.That(shutdownCalls, Is.EqualTo(0));
            Assert.That(retry, Is.EqualTo(ClosingAction.Cancel));
        }
    }

    [Test]
    public async Task OnClosing_ShutdownThrowsSynchronously_ShowsWindowAndNotifiesFailureAsync() {
        options.ShutdownAsync = _ => throw new InvalidOperationException("boom");
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
    }

    [Test]
    public async Task RequestExit_ShutdownFails_ResetsExitRequestSoNextCloseFollowsBehaviorAsync() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        options.ShutdownAsync = _ => Task.FromException(new InvalidOperationException("boom"));
        CloseCoordinator sut = CreateSut();
        sut.RequestExit();
        sut.OnClosing();
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        ClosingAction next = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(next, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(surface.HideCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public void OnClosing_ShutdownThrowsBeforeReturningTask_RestoreAndNoticeAreDeferredUntilAfterHandlerReturns() {
        surface.DeferPosts = true;
        options.ShutdownAsync = _ => throw new InvalidOperationException("sync");
        CloseCoordinator sut = CreateSut();

        ClosingAction action = sut.OnClosing();
        int showDuringHandler = surface.ShowCalls;
        int noticesDuringHandler = surface.Notices.Count;
        int postedDuringHandler = surface.PostedActions.Count;
        surface.RunPostedActions();

        using (Assert.EnterMultipleScope()) {
            Assert.That(action, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(showDuringHandler, Is.EqualTo(0));
            Assert.That(noticesDuringHandler, Is.EqualTo(0));
            Assert.That(postedDuringHandler, Is.EqualTo(1));
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
        }
    }

    [Test]
    public void OnClosing_ShutdownReturnsFaultedTask_RestoreAndNoticeAreDeferredUntilAfterHandlerReturns() {
        surface.DeferPosts = true;
        options.ShutdownAsync = _ => Task.FromException(new InvalidOperationException("faulted"));
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        int showDuringHandler = surface.ShowCalls;
        int noticesDuringHandler = surface.Notices.Count;
        surface.RunPostedActions();

        using (Assert.EnterMultipleScope()) {
            Assert.That(showDuringHandler, Is.EqualTo(0));
            Assert.That(noticesDuringHandler, Is.EqualTo(0));
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
        }
    }

    [Test]
    public void OnClosing_SyncFailure_AllowsRetryAfterRestore() {
        surface.DeferPosts = true;
        int calls = 0;
        options.ShutdownAsync = _ => {
            calls++;
            throw new InvalidOperationException("sync");
        };
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();
        surface.RunPostedActions();

        ClosingAction retry = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(retry, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(calls, Is.EqualTo(2));
        }
    }

    [Test]
    public void OnClosing_HideThrows_ShowAndNoticeAreDeferredUntilAfterHandlerReturns() {
        surface.DeferPosts = true;
        options.Behavior = CloseBehavior.MinimizeToTray;
        surface.HideFailure = new InvalidOperationException("hide");
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        int showDuringHandler = surface.ShowCalls;
        surface.RunPostedActions();

        using (Assert.EnterMultipleScope()) {
            Assert.That(showDuringHandler, Is.EqualTo(0));
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.TrayUnavailableMessage }));
        }
    }

    [Test]
    public void OnClosing_ShowThrowsInsideDeferredRestore_StillShowsNotice() {
        surface.DeferPosts = true;
        surface.ShowFailure = new InvalidOperationException("show");
        options.ShutdownAsync = _ => throw new InvalidOperationException("sync");
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();

        surface.RunPostedActions();

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task IsCloseInProgress_DuringShutdown_IsTrueAndFalseAfterFailureAsync() {
        TaskCompletionSource running = new();
        options.ShutdownAsync = _ => running.Task;
        CloseCoordinator sut = CreateSut();
        bool before = sut.IsCloseInProgress;

        sut.OnClosing();
        bool during = sut.IsCloseInProgress;
        running.SetException(new InvalidOperationException("boom"));
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);
        bool afterFailure = sut.IsCloseInProgress;

        using (Assert.EnterMultipleScope()) {
            Assert.That(before, Is.False);
            Assert.That(during, Is.True);
            Assert.That(afterFailure, Is.False);
        }
    }

    [Test]
    public void IsCloseInProgress_AfterShutdownSucceeds_StaysTrueUntilWindowCloses() {
        options.ShutdownAsync = CompletedShutdown;
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();

        Assert.That(sut.IsCloseInProgress, Is.True);
    }

    [Test]
    public void IsCloseInProgress_MinimizeToTray_IsFalse() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        options.ShutdownAsync = CompletedShutdown;
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();

        Assert.That(sut.IsCloseInProgress, Is.False);
    }

    [Test]
    public void CloseStateRegistry_RegisteredWindow_ReportsCloseProgressOfItsCoordinator() {
        TaskCompletionSource running = new();
        options.ShutdownAsync = _ => running.Task;
        CloseCoordinator sut = CreateSut();
        object window = new();
        bool unregistered = CloseStateRegistry.IsCloseInProgress(window);

        CloseStateRegistry.Register(window, sut);
        bool beforeClose = CloseStateRegistry.IsCloseInProgress(window);
        sut.OnClosing();
        bool duringClose = CloseStateRegistry.IsCloseInProgress(window);
        CloseStateRegistry.Unregister(window, sut);
        bool afterUnregister = CloseStateRegistry.IsCloseInProgress(window);

        using (Assert.EnterMultipleScope()) {
            Assert.That(unregistered, Is.False);
            Assert.That(beforeClose, Is.False);
            Assert.That(duringClose, Is.True);
            Assert.That(afterUnregister, Is.False);
            Assert.That(CloseStateRegistry.IsCloseInProgress(null), Is.False);
        }
    }

    [Test]
    public void CloseStateRegistry_UnregisterWithOtherCoordinator_KeepsRegistration() {
        options.ShutdownAsync = CompletedShutdown;
        CloseCoordinator registered = CreateSut();
        CloseCoordinator other = CreateSut();
        object window = new();
        CloseStateRegistry.Register(window, registered);

        CloseStateRegistry.Unregister(window, other);
        registered.OnClosing();

        Assert.That(CloseStateRegistry.IsCloseInProgress(window), Is.True);
    }

    [Test]
    public void OnClosing_ShutdownInProgress_SecondCloseIsCancelledAndIgnored() {
        TaskCompletionSource running = new();
        options.ShutdownAsync = _ => {
            shutdownCalls++;
            return running.Task;
        };
        CloseCoordinator sut = CreateSut();

        ClosingAction first = sut.OnClosing();
        ClosingAction second = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(ClosingAction.Cancel));
            Assert.That(second, Is.EqualTo(ClosingAction.CancelAndIgnore));
            Assert.That(shutdownCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public void OnClosing_MinimizeToTrayWithoutTray_KeepsWindowOpenAndNotifies() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        tryShowTray = null;
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.CancelAndKeepOpen));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.TrayUnavailableMessage }));
            Assert.That(surface.HideCalls, Is.EqualTo(0));
        }
    }

    [Test]
    public void OnClosing_MinimizeToTrayAndTryShowFails_KeepsWindowOpenAndNotifies() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        tryShowTray = () => false;
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.CancelAndKeepOpen));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.TrayUnavailableMessage }));
            Assert.That(surface.HideCalls, Is.EqualTo(0));
        }
    }

    [Test]
    public void OnClosing_TryShowTrayThrows_KeepsWindowOpenAndLogsWarning() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        tryShowTray = () => throw new InvalidOperationException("tray");
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.CancelAndKeepOpen));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void OnClosing_HideThrows_ShowsWindowAndNotifies() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        surface.HideFailure = new InvalidOperationException("hide");
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.CancelAndKeepOpen));
            Assert.That(surface.ShowCalls, Is.EqualTo(1));
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.TrayUnavailableMessage }));
        }
    }

    [TestCase("我的 App")]
    [TestCase(null)]
    public void OnClosing_TrayUnavailable_PassesNoticeTitle(string? title) {
        options.Behavior = CloseBehavior.MinimizeToTray;
        options.NoticeTitle = title;
        tryShowTray = () => false;
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();

        Assert.That(surface.NoticeTitles, Is.EqualTo(new[] { title }));
    }

    [Test]
    public void OnClosing_NoticeTitleNotSet_PassesNullTitle() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        tryShowTray = () => false;
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();

        Assert.That(surface.NoticeTitles, Is.EqualTo(new string?[] { null }));
    }

    [TestCase("我的 App")]
    [TestCase(null)]
    public async Task OnClosing_ShutdownExceedsTimeout_PassesNoticeTitleAsync(string? title) {
        options.NoticeTitle = title;
        options.ShutdownAsync = _ => new TaskCompletionSource().Task;
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        time.Advance(options.ShutdownTimeout);
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownTimedOutMessage }));
            Assert.That(surface.NoticeTitles, Is.EqualTo(new[] { title }));
        }
    }

    [TestCase("我的 App")]
    [TestCase(null)]
    public async Task OnClosing_ShutdownThrows_PassesNoticeTitleAsync(string? title) {
        options.NoticeTitle = title;
        options.ShutdownAsync = _ => Task.FromException(new InvalidOperationException("boom"));
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.Notices, Is.EqualTo(new[] { WpfTexts.ShutdownFailedMessage }));
            Assert.That(surface.NoticeTitles, Is.EqualTo(new[] { title }));
        }
    }

    [Test]
    public void OnClosing_NoticeTitleChangedBeforeNoticeShown_PassesLatestTitle() {
        surface.DeferPosts = true;
        options.NoticeTitle = "舊標題";
        options.ShutdownAsync = _ => Task.FromException(new InvalidOperationException("faulted"));
        CloseCoordinator sut = CreateSut();
        sut.OnClosing();

        options.NoticeTitle = "新標題";
        surface.RunPostedActions();

        Assert.That(surface.NoticeTitles, Is.EqualTo(new[] { "新標題" }));
    }

    [TestCase("")]
    [TestCase(" ")]
    public void Constructor_BlankNoticeTitle_ThrowsArgumentException(string title) {
        options.NoticeTitle = title;

        Assert.Throws<ArgumentException>(() => CreateSut());
    }

    [Test]
    public void OnClosing_BehaviorProviderThrows_TreatsAsExitAndLogsWarning() {
        options.BehaviorProvider = () => throw new InvalidOperationException("provider");
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.AllowClose));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void OnClosing_BehaviorProviderReturnsUndefinedValue_TreatsAsExit() {
        options.BehaviorProvider = () => (CloseBehavior)99;
        CloseCoordinator sut = CreateSut();

        ClosingAction result = sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ClosingAction.AllowClose));
            Assert.That(surface.HideCalls, Is.EqualTo(0));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_NonPositiveShutdownTimeout_ThrowsArgumentOutOfRangeException(int seconds) {
        options.ShutdownTimeout = TimeSpan.FromSeconds(seconds);

        Assert.Throws<ArgumentOutOfRangeException>(() => CreateSut());
    }

    [Test]
    public void Constructor_BlankNoticeMessage_ThrowsArgumentException() {
        options.ShutdownFailedMessage = " ";

        Assert.Throws<ArgumentException>(() => CreateSut());
    }

    [Test]
    public void OnClosing_Signature_IsSynchronousAndReturnsClosingAction() {
        Assert.That(typeof(CloseCoordinator).GetMethod("OnClosing", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.ReturnType, Is.EqualTo(typeof(ClosingAction)));
    }

    private Task CompletedShutdown(CancellationToken token) {
        shutdownCalls++;
        return Task.CompletedTask;
    }

    private CloseCoordinator CreateSut() {
        return new CloseCoordinator(surface, tryShowTray, options, time, logger);
    }

    private sealed class FakeSurface : ICloseSurface {
        public int HideCalls { get; private set; }

        public int ShowCalls { get; private set; }

        public int RequestCloseCalls { get; private set; }

        public List<string> Notices { get; } = [];

        public List<string?> NoticeTitles { get; } = [];

        public Exception? HideFailure { get; set; }

        public Exception? ShowFailure { get; set; }

        public TaskCompletionSource NoticeShown { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool DeferPosts { get; set; }

        public Queue<Action> PostedActions { get; } = [];

        public int PostCalls { get; private set; }

        public void RunPostedActions() {
            while (PostedActions.Count > 0) {
                PostedActions.Dequeue()();
            }
        }

        public void Post(Action action) {
            PostCalls++;
            if (DeferPosts) {
                PostedActions.Enqueue(action);
                return;
            }

            action();
        }

        public void Hide() {
            HideCalls++;
            if (HideFailure is not null) {
                throw HideFailure;
            }
        }

        public void Show() {
            ShowCalls++;
            if (ShowFailure is not null) {
                throw ShowFailure;
            }
        }

        public void RequestClose() {
            RequestCloseCalls++;
        }

        public void ShowNotice(string message, string? title) {
            Notices.Add(message);
            NoticeTitles.Add(title);
            NoticeShown.TrySetResult();
        }
    }
}
