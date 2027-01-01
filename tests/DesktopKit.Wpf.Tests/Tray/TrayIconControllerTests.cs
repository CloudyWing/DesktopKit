using System.Windows.Threading;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

[TestFixture]
public sealed class TrayIconControllerTests {
    private FakeDispatcher dispatcher = null!;
    private FakeAdapter adapter = null!;
    private ListLogger<TrayIconControllerTests> logger = null!;

    [SetUp]
    public void SetUp() {
        dispatcher = new FakeDispatcher();
        adapter = new FakeAdapter(dispatcher);
        logger = new ListLogger<TrayIconControllerTests>();
    }

    [Test]
    public void TryShow_FirstCall_CreatesOnceWithOptionsAndShows() {
        TrayIconOptions options = new() { ToolTip = "提示", IconUri = new Uri("icons/a.ico", UriKind.Relative) };
        TrayIconController sut = CreateSut(options);

        bool result = sut.TryShow();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(sut.IsVisible, Is.True);
            Assert.That(adapter.CreateCalls, Has.Count.EqualTo(1));
            Assert.That(adapter.CreateCalls[0], Is.EqualTo(("提示", options.IconUri)));
            Assert.That(adapter.VisibleValues, Is.EqualTo(new[] { true }));
        }
    }

    [Test]
    public void TryShow_AfterHide_ShowsAgainWithoutCreatingAgain() {
        TrayIconController sut = CreateSut();
        sut.TryShow();

        sut.Hide();
        bool visibleAfterHide = sut.IsVisible;
        bool result = sut.TryShow();

        using (Assert.EnterMultipleScope()) {
            Assert.That(visibleAfterHide, Is.False);
            Assert.That(result, Is.True);
            Assert.That(adapter.CreateCalls, Has.Count.EqualTo(1));
            Assert.That(adapter.VisibleValues, Is.EqualTo(new[] { true, false, true }));
        }
    }

    [Test]
    public void Hide_NeverShown_DoesNothing() {
        TrayIconController sut = CreateSut();

        sut.Hide();

        Assert.That(adapter.VisibleValues, Is.Empty);
    }

    [TestCase(StatusKind.Info, "Info")]
    [TestCase(StatusKind.Success, "Info")]
    [TestCase(StatusKind.Warning, "Warning")]
    [TestCase(StatusKind.Error, "Error")]
    [TestCase((StatusKind)99, "Info")]
    public void TryShowBalloon_Kind_MapsToIconAndFiveSecondTimeout(StatusKind kind, string expectedIcon) {
        TrayIconController sut = CreateSut();
        sut.TryShow();

        bool result = sut.TryShowBalloon("標題", "內容", kind);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(adapter.Balloons, Is.EqualTo(new[] { ("標題", "內容", Enum.Parse<TrayBalloonIcon>(expectedIcon), 5000) }));
        }
    }

    [Test]
    public void AdapterEvents_Raised_AreForwardedOnce() {
        TrayIconController sut = CreateSut();
        int open = 0;
        int balloon = 0;
        sut.OpenRequested += (_, _) => open++;
        sut.BalloonClicked += (_, _) => balloon++;

        adapter.RaiseOpen();
        adapter.RaiseBalloonClicked();

        Assert.That((open, balloon), Is.EqualTo((1, 1)));
    }

    [Test]
    public void Dispose_AfterShow_DisposesAdapterOnceAndStopsForwarding() {
        TrayIconController sut = CreateSut();
        sut.TryShow();
        int open = 0;
        sut.OpenRequested += (_, _) => open++;

        sut.Dispose();
        sut.Dispose();
        adapter.RaiseOpen();

        using (Assert.EnterMultipleScope()) {
            Assert.That(adapter.DisposeCalls, Is.EqualTo(1));
            Assert.That(open, Is.EqualTo(0));
            Assert.That(sut.IsVisible, Is.False);
        }
    }

    [Test]
    public void Dispose_SecondCall_DoesNotSwitchToDispatcher() {
        TrayIconController sut = CreateSut();
        sut.Dispose();
        int invokeCountAfterFirst = dispatcher.InvokeCount;

        sut.Dispose();

        Assert.That(dispatcher.InvokeCount, Is.EqualTo(invokeCountAfterFirst));
    }

    [Test]
    public void TryShow_CreateThrows_ReturnsFalseLogsOneWarningAndRetriesNextTime() {
        adapter.CreateFailures.Enqueue(new InvalidOperationException("boom"));
        TrayIconController sut = CreateSut();

        bool first = sut.TryShow();
        bool visibleAfterFailure = sut.IsVisible;
        bool second = sut.TryShow();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.False);
            Assert.That(visibleAfterFailure, Is.False);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
            Assert.That(second, Is.True);
            Assert.That(adapter.CreateCalls, Has.Count.EqualTo(2));
        }
    }

    [Test]
    public void TryShow_SetVisibleThrows_ReturnsFalseAndRetriesWithoutCreatingAgain() {
        adapter.SetVisibleFailures.Enqueue(new InvalidOperationException("boom"));
        TrayIconController sut = CreateSut();

        bool first = sut.TryShow();
        bool second = sut.TryShow();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.False);
            Assert.That(second, Is.True);
            Assert.That(adapter.CreateCalls, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void TryShowBalloon_NotShown_ReturnsFalseWithoutAdapterCall() {
        TrayIconController sut = CreateSut();

        bool result = sut.TryShowBalloon("T", "M", StatusKind.Info);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(adapter.Balloons, Is.Empty);
            Assert.That(adapter.CreateCalls, Is.Empty);
        }
    }

    [Test]
    public void TryShowBalloon_AdapterThrows_ReturnsFalseAndLogsWarning() {
        TrayIconController sut = CreateSut();
        sut.TryShow();
        adapter.BalloonFailure = new InvalidOperationException("boom");

        bool result = sut.TryShowBalloon("T", "M", StatusKind.Info);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void TryShow_AfterDispose_ReturnsFalseWithoutAdapterCall() {
        TrayIconController sut = CreateSut();
        sut.Dispose();
        int callsBefore = adapter.TotalCalls;

        bool result = sut.TryShow();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(adapter.TotalCalls, Is.EqualTo(callsBefore));
        }
    }

    [Test]
    public void AllOperations_AdapterCalls_RunInsideDispatcher() {
        TrayIconController sut = CreateSut();

        sut.TryShow();
        sut.TryShowBalloon("T", "M", StatusKind.Warning);
        sut.Hide();
        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(adapter.TotalCalls, Is.GreaterThan(0));
            Assert.That(adapter.CallsOutsideDispatcher, Is.EqualTo(0));
        }
    }

    [Test]
    public void MenuRequested_Raised_CallsMenuOpeningBeforeShowMenuAndLayoutHasUpdates() {
        TrayMenuItem item = new("舊");
        TrayIconOptions options = new() { ToolTip = "T" };
        options.MenuItems.Add(item);
        List<string> order = [];
        options.MenuOpening = () => {
            order.Add("opening");
            item.Text = "新";
            item.IsChecked = true;
        };
        adapter.OnShowMenu = () => order.Add("show");
        TrayIconController sut = CreateSut(options);

        adapter.RaiseMenuRequested();

        TrayMenuNode node = adapter.ShownLayouts[0].Nodes[1];
        using (Assert.EnterMultipleScope()) {
            Assert.That(order, Is.EqualTo(new[] { "opening", "show" }));
            Assert.That(node.Text, Is.EqualTo("新"));
            Assert.That(node.IsChecked, Is.True);
        }
    }

    [Test]
    public void MenuRequested_MenuOpeningChangesVisibility_ReflectedInSameOpening() {
        TrayMenuItem item = new("A");
        TrayIconOptions options = new() { ToolTip = "T" };
        options.MenuItems.Add(item);
        bool isVisible = false;
        options.MenuOpening = () => item.IsVisible = isVisible;
        TrayIconController sut = CreateSut(options);

        adapter.RaiseMenuRequested();
        isVisible = true;
        adapter.RaiseMenuRequested();

        using (Assert.EnterMultipleScope()) {
            Assert.That(adapter.ShownLayouts[0].Nodes.Select(node => node.Text), Does.Not.Contain("A"));
            Assert.That(adapter.ShownLayouts[1].Nodes.Select(node => node.Text), Does.Contain("A"));
        }
    }

    [Test]
    public void MenuRequested_FirstItemHidden_SelectionRaisesOnlySecondItemClick() {
        TrayMenuItem first = new("A") { IsVisible = false };
        TrayMenuItem second = new("B");
        TrayIconOptions options = new() { ToolTip = "T" };
        options.MenuItems.Add(first);
        options.MenuItems.Add(second);
        TrayIconController sut = CreateSut(options);
        int firstClick = 0;
        int secondClick = 0;
        first.Click += (_, _) => firstClick++;
        second.Click += (_, _) => secondClick++;
        adapter.OnShowMenu = () => adapter.MenuSelections.Enqueue(
            adapter.ShownLayouts[^1].Nodes.Single(node => node.Text == "B").CommandId
        );

        adapter.RaiseMenuRequested();

        Assert.That((firstClick, secondClick), Is.EqualTo((0, 1)));
    }

    [Test]
    public void MenuRequested_MenuOpeningDisposesController_DoesNotShowMenu() {
        TrayIconOptions options = new() { ToolTip = "T" };
        TrayIconController? sut = null;
        options.MenuOpening = () => sut!.Dispose();
        sut = CreateSut(options);

        adapter.RaiseMenuRequested();

        Assert.That(adapter.ShownLayouts, Is.Empty);
    }

    [Test]
    public void MenuRequested_NoMenuOpening_ShowsMenu() {
        TrayIconController sut = CreateSut();

        adapter.RaiseMenuRequested();

        Assert.That(adapter.ShownLayouts, Has.Count.EqualTo(1));
    }

    [Test]
    public void MenuRequested_SelectionIds_RaiseOpenExitOrItemClickOnce() {
        TrayMenuItem item = new("A");
        TrayIconOptions options = new() { ToolTip = "T" };
        options.MenuItems.Add(item);
        TrayIconController sut = CreateSut(options);
        int open = 0;
        int exit = 0;
        int click = 0;
        sut.OpenRequested += (_, _) => open++;
        sut.ExitRequested += (_, _) => exit++;
        item.Click += (_, _) => click++;

        adapter.MenuSelections.Enqueue(1);
        adapter.RaiseMenuRequested();
        (int open, int exit, int click) afterOpen = (open, exit, click);
        adapter.MenuSelections.Enqueue(2);
        adapter.RaiseMenuRequested();
        (int open, int exit, int click) afterExit = (open, exit, click);
        adapter.MenuSelections.Enqueue(3);
        adapter.RaiseMenuRequested();

        using (Assert.EnterMultipleScope()) {
            Assert.That(afterOpen, Is.EqualTo((1, 0, 0)));
            Assert.That(afterExit, Is.EqualTo((1, 1, 0)));
            Assert.That((open, exit, click), Is.EqualTo((1, 1, 1)));
        }
    }

    [Test]
    public void MenuRequested_NothingSelected_RaisesNoEvent() {
        TrayMenuItem item = new("A");
        TrayIconOptions options = new() { ToolTip = "T" };
        options.MenuItems.Add(item);
        TrayIconController sut = CreateSut(options);
        int raised = 0;
        sut.OpenRequested += (_, _) => raised++;
        sut.ExitRequested += (_, _) => raised++;
        item.Click += (_, _) => raised++;
        adapter.MenuSelections.Enqueue(0);
        adapter.MenuSelections.Enqueue(999);

        adapter.RaiseMenuRequested();
        adapter.RaiseMenuRequested();

        Assert.That(raised, Is.EqualTo(0));
    }

    [Test]
    public void MenuRequested_ShowMenuThrows_DoesNotThrowAndLogsEvent4305() {
        TrayIconController sut = CreateSut();
        adapter.MenuFailure = new InvalidOperationException("boom");

        Assert.DoesNotThrow(adapter.RaiseMenuRequested);

        Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4305 }));
    }

    [Test]
    public void MenuRequested_AfterDispose_DoesNotShowMenu() {
        TrayIconController sut = CreateSut();
        sut.Dispose();

        adapter.RaiseMenuRequested();

        Assert.That(adapter.ShownLayouts, Is.Empty);
    }

    [Test]
    public void MenuRequested_WhileMenuIsShowing_IgnoresSecondRequest() {
        TrayIconController sut = CreateSut();
        adapter.OnShowMenu = adapter.RaiseMenuRequested;

        adapter.RaiseMenuRequested();

        Assert.That(adapter.ShownLayouts, Has.Count.EqualTo(1));
    }

    [Test]
    public void MenuRequested_DisposedWhileMenuIsShowing_DoesNotRaiseClick() {
        TrayMenuItem item = new("A");
        TrayIconOptions options = new() { ToolTip = "T" };
        options.MenuItems.Add(item);
        TrayIconController sut = CreateSut(options);
        int click = 0;
        item.Click += (_, _) => click++;
        adapter.OnShowMenu = sut.Dispose;
        adapter.MenuSelections.Enqueue(3);

        adapter.RaiseMenuRequested();

        Assert.That(click, Is.EqualTo(0));
    }

    [Test]
    public void MenuRequested_MenuOpeningThrows_PropagatesWithoutShowMenuAndAllowsNextRequest() {
        TrayIconOptions options = new() { ToolTip = "T" };
        int calls = 0;
        options.MenuOpening = () => {
            if (calls++ == 0) {
                throw new InvalidOperationException("boom");
            }
        };
        TrayIconController sut = CreateSut(options);

        Assert.Throws<InvalidOperationException>(adapter.RaiseMenuRequested);
        int shownAfterFailure = adapter.ShownLayouts.Count;
        adapter.RaiseMenuRequested();

        using (Assert.EnterMultipleScope()) {
            Assert.That(shownAfterFailure, Is.EqualTo(0));
            Assert.That(adapter.ShownLayouts, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void SetToolTip_Shown_UpdatesAdapterOnceWithoutCreatingAgain() {
        TrayIconController sut = CreateSut();
        sut.TryShow();

        sut.SetToolTip("新提示");

        using (Assert.EnterMultipleScope()) {
            Assert.That(adapter.ToolTips, Is.EqualTo(new[] { "新提示" }));
            Assert.That(adapter.CreateCalls, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void SetToolTip_SameText_DoesNotCallAdapter() {
        TrayIconController sut = CreateSut();
        sut.TryShow();

        sut.SetToolTip("提示");

        Assert.That(adapter.ToolTips, Is.Empty);
    }

    [Test]
    public void SetToolTip_NotCreated_CreateUsesNewText() {
        TrayIconController sut = CreateSut();

        sut.SetToolTip("新提示");
        sut.TryShow();

        using (Assert.EnterMultipleScope()) {
            Assert.That(adapter.CreateCalls.Single().ToolTip, Is.EqualTo("新提示"));
            Assert.That(adapter.ToolTips, Is.Empty);
        }
    }

    [Test]
    public void SetToolTip_Hidden_NextShowHasNewText() {
        TrayIconController sut = CreateSut();
        sut.TryShow();
        sut.Hide();

        sut.SetToolTip("新提示");
        sut.TryShow();

        using (Assert.EnterMultipleScope()) {
            Assert.That(adapter.ToolTips, Is.EqualTo(new[] { "新提示" }));
            Assert.That(adapter.CreateCalls, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task SetToolTip_FromNonUiThread_CallsAdapterOnDispatcherThreadAsync() {
        using DispatcherThread uiThread = new();
        FakeAdapter threadedAdapter = new(new FakeDispatcher());
        TrayIconController sut = new(
            new TrayIconOptions { ToolTip = "提示" },
            threadedAdapter,
            new WpfUiDispatcher(uiThread.Dispatcher),
            logger
        );
        sut.TryShow();

        await Task.Run(() => sut.SetToolTip("新提示"));
        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(threadedAdapter.ToolTips, Is.EqualTo(new[] { "新提示" }));
            Assert.That(threadedAdapter.ToolTipThreadIds, Is.EqualTo(new[] { uiThread.Dispatcher.Thread.ManagedThreadId }));
        }
    }

    [Test]
    public void TryShow_OptionsTextTooLong_CreatesWithTruncatedText() {
        TrayIconController sut = CreateSut(new TrayIconOptions { ToolTip = new string('a', 200) });

        bool result = sut.TryShow();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(adapter.CreateCalls.Single().ToolTip, Has.Length.EqualTo(127));
        }
    }

    [Test]
    public void SetToolTip_TextTooLong_AdapterReceivesTruncatedText() {
        TrayIconController sut = CreateSut();
        sut.TryShow();

        sut.SetToolTip(new string('a', 200));

        Assert.That(adapter.ToolTips.Single(), Has.Length.EqualTo(127));
    }

    [Test]
    public void SetToolTip_AdapterThrows_LogsEvent4306AndNextShowRetries() {
        TrayIconController sut = CreateSut();
        sut.TryShow();
        adapter.ToolTipFailures.Enqueue(new InvalidOperationException("boom"));

        sut.SetToolTip("新提示");
        bool result = sut.TryShow();

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4306 }));
            Assert.That(result, Is.True);
            Assert.That(adapter.ToolTips, Is.EqualTo(new[] { "新提示" }));
        }
    }

    [TestCase("")]
    [TestCase("  ")]
    [TestCase(null)]
    public void SetToolTip_BlankText_ThrowsArgumentExceptionWithoutAdapterCall(string? toolTip) {
        TrayIconController sut = CreateSut();
        sut.TryShow();

        Assert.Catch<ArgumentException>(() => sut.SetToolTip(toolTip!));

        Assert.That(adapter.ToolTips, Is.Empty);
    }

    [Test]
    public void SetToolTip_AfterDispose_DoesNothing() {
        TrayIconController sut = CreateSut();
        sut.TryShow();
        sut.Dispose();
        int callsBefore = adapter.TotalCalls;
        int invokesBefore = dispatcher.InvokeCount;

        Assert.DoesNotThrow(() => sut.SetToolTip("新提示"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(adapter.TotalCalls, Is.EqualTo(callsBefore));
            Assert.That(dispatcher.InvokeCount, Is.EqualTo(invokesBefore));
        }
    }

    [Test]
    public async Task Members_AfterDispatcherShutdown_DoNotThrowAndReturnFalseAsync() {
        using DispatcherThread uiThread = new();
        FakeAdapter threadedAdapter = new(new FakeDispatcher());
        TrayIconController sut = CreateThreadedSut(uiThread, threadedAdapter);
        Assert.That(sut.TryShow(), Is.True);
        uiThread.Dispose();
        int callsBefore = threadedAdapter.TotalCalls;

        bool[] results = await Task.Run(() => {
            bool shown = sut.TryShow();
            sut.SetToolTip("新提示");
            sut.Hide();
            bool balloon = sut.TryShowBalloon("標題", "內容", StatusKind.Info);
            bool taggedBalloon = sut.TryShowBalloon("標題", "內容", StatusKind.Info, "data", true);
            sut.Dispose();
            return new[] { shown, balloon, taggedBalloon };
        }).WaitAsync(TimeSpan.FromSeconds(30));

        using (Assert.EnterMultipleScope()) {
            Assert.That(results, Is.All.False);
            Assert.That(sut.IsVisible, Is.False);
            Assert.That(threadedAdapter.TotalCalls, Is.EqualTo(callsBefore));
        }
    }

    [Test]
    public async Task Members_QueuedWhenDispatcherShutsDown_DoNotThrowAndReturnFalseAsync() {
        using DispatcherThread uiThread = new();
        FakeAdapter threadedAdapter = new(new FakeDispatcher());
        TrayIconController sut = CreateThreadedSut(uiThread, threadedAdapter);
        Assert.That(sut.TryShow(), Is.True);
        int callsBefore = threadedAdapter.TotalCalls;
        using ManualResetEventSlim release = new();
        TaskCompletionSource blocking = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = uiThread.Dispatcher.BeginInvoke(() => {
            blocking.SetResult();
            release.Wait(TimeSpan.FromSeconds(30));
            uiThread.Dispatcher.InvokeShutdown();
        });

        // Invoke 的優先序高於 BeginInvoke，阻塞的回呼開始後才能投遞，否則呼叫會先執行。
        await blocking.Task.WaitAsync(TimeSpan.FromSeconds(30));
        using SemaphoreSlim posted = new(0);
        uiThread.Dispatcher.Hooks.OperationPosted += (_, _) => posted.Release();

        Task<bool> show;
        Task toolTip;
        Task hide;
        Task<bool> balloon;
        Task<bool> taggedBalloon;
        Task dispose;
        try {
            show = Task.Run(sut.TryShow);
            toolTip = Task.Run(() => sut.SetToolTip("新提示"));
            hide = Task.Run(sut.Hide);
            balloon = Task.Run(() => sut.TryShowBalloon("標題", "內容", StatusKind.Info));
            taggedBalloon = Task.Run(() => sut.TryShowBalloon("標題", "內容", StatusKind.Info, "data", true));
            for (int i = 0; i < 5; i++) {
                Assert.That(await posted.WaitAsync(TimeSpan.FromSeconds(30)), Is.True);
            }

            // 其他呼叫都排入佇列後才釋放，否則釋放旗標會讓更換提示文字提早返回。
            dispose = Task.Run(sut.Dispose);
            Assert.That(await posted.WaitAsync(TimeSpan.FromSeconds(30)), Is.True);
        } finally {
            release.Set();
        }

        await Task.WhenAll(show, toolTip, hide, balloon, taggedBalloon, dispose).WaitAsync(TimeSpan.FromSeconds(30));

        using (Assert.EnterMultipleScope()) {
            Assert.That(new[] { await show, await balloon, await taggedBalloon }, Is.All.False);
            Assert.That(sut.IsVisible, Is.False);
            Assert.That(threadedAdapter.TotalCalls, Is.EqualTo(callsBefore));
        }
    }

    [Test]
    public void TryShow_AfterDisposeSkippedByShutdown_DoesNotShowIcon() {
        TrayIconController sut = CreateSut();
        sut.TryShow();
        dispatcher.HasShutdownStarted = true;
        dispatcher.Failure = new OperationCanceledException();
        sut.Dispose();
        int callsBefore = adapter.TotalCalls;

        // 建立圖示的執行緒在訊息迴圈結束後仍可直接呼叫，回呼會在該執行緒執行。
        dispatcher.Failure = null;
        bool shown = sut.TryShow();
        sut.SetToolTip("later");
        sut.Hide();
        bool balloonShown = sut.TryShowBalloon("title", "message", default);

        using (Assert.EnterMultipleScope()) {
            Assert.That(shown, Is.False);
            Assert.That(balloonShown, Is.False);
            Assert.That(sut.IsVisible, Is.False);
            Assert.That(adapter.TotalCalls, Is.EqualTo(callsBefore));
        }
    }

    [Test]
    public void TryShow_CanceledWhileDispatcherRunning_Throws() {
        TrayIconController sut = CreateSut();
        dispatcher.Failure = new OperationCanceledException();

        Assert.Catch<OperationCanceledException>(() => sut.TryShow());
    }

    [Test]
    public void SetToolTip_CallbackCanceledDuringShutdown_Throws() {
        TrayIconController sut = new(
            new TrayIconOptions { ToolTip = "提示" },
            adapter,
            dispatcher,
            new CancelingLogger()
        );
        sut.TryShow();
        adapter.ToolTipFailures.Enqueue(new InvalidOperationException("boom"));
        dispatcher.HasShutdownStarted = true;

        Assert.Catch<OperationCanceledException>(() => sut.SetToolTip("新提示"));
    }

    private TrayIconController CreateThreadedSut(DispatcherThread uiThread, FakeAdapter threadedAdapter) {
        return new TrayIconController(
            new TrayIconOptions { ToolTip = "提示" },
            threadedAdapter,
            new WpfUiDispatcher(uiThread.Dispatcher),
            logger
        );
    }

    private TrayIconController CreateSut(TrayIconOptions? options = null) {
        return new TrayIconController(options ?? new TrayIconOptions { ToolTip = "提示" }, adapter, dispatcher, logger);
    }

    private sealed class DispatcherThread : IDisposable {
        private readonly Thread thread;

        public DispatcherThread() {
            TaskCompletionSource<Dispatcher> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
            thread = new Thread(() => {
                ready.SetResult(Dispatcher.CurrentDispatcher);
                Dispatcher.Run();
            }) {
                IsBackground = true
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Dispatcher = ready.Task.GetAwaiter().GetResult();
        }

        public Dispatcher Dispatcher { get; }

        public void Dispose() {
            if (!Dispatcher.HasShutdownStarted) {
                Dispatcher.InvokeShutdown();
            }

            thread.Join(TimeSpan.FromSeconds(5));
        }
    }

    private sealed class CancelingLogger : ILogger {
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
            throw new OperationCanceledException();
        }
    }

    private sealed class FakeDispatcher : IUiDispatcher {
        public bool IsInside { get; private set; }

        public int InvokeCount { get; private set; }

        public bool HasShutdownStarted { get; set; }

        public Exception? Failure { get; set; }

        public void Invoke(Action action) {
            InvokeCount++;
            bool previous = IsInside;
            IsInside = true;
            try {
                action();
            } finally {
                IsInside = previous;
            }
        }

        public T Invoke<T>(Func<T> function) {
            InvokeCount++;
            if (Failure is not null) {
                throw Failure;
            }

            bool previous = IsInside;
            IsInside = true;
            try {
                return function();
            } finally {
                IsInside = previous;
            }
        }
    }

    private sealed class FakeAdapter : ITrayIconAdapter {
        private readonly FakeDispatcher dispatcher;

        public FakeAdapter(FakeDispatcher dispatcher) {
            this.dispatcher = dispatcher;
        }

        public event EventHandler? OpenRequested;

        public event EventHandler? MenuRequested;

        public event EventHandler? BalloonClicked;

        public List<(string ToolTip, Uri? IconUri)> CreateCalls { get; } = [];

        public List<TrayMenuLayout> ShownLayouts { get; } = [];

        public Queue<int> MenuSelections { get; } = [];

        public Exception? MenuFailure { get; set; }

        public Action? OnShowMenu { get; set; }

        public List<bool> VisibleValues { get; } = [];

        public List<(string Title, string Message, TrayBalloonIcon Icon, int Timeout)> Balloons { get; } = [];

        public Queue<Exception> CreateFailures { get; } = [];

        public Queue<Exception> SetVisibleFailures { get; } = [];

        public Exception? BalloonFailure { get; set; }

        public List<string> ToolTips { get; } = [];

        public List<int> ToolTipThreadIds { get; } = [];

        public Queue<Exception> ToolTipFailures { get; } = [];

        public int DisposeCalls { get; private set; }

        public int TotalCalls { get; private set; }

        public int CallsOutsideDispatcher { get; private set; }

        public void Create(string toolTip, Uri? iconUri) {
            Record();
            CreateCalls.Add((toolTip, iconUri));
            if (CreateFailures.Count > 0) {
                throw CreateFailures.Dequeue();
            }
        }

        public void SetVisible(bool isVisible) {
            Record();
            if (SetVisibleFailures.Count > 0) {
                throw SetVisibleFailures.Dequeue();
            }

            VisibleValues.Add(isVisible);
        }

        public void SetToolTip(string toolTip) {
            Record();
            if (ToolTipFailures.Count > 0) {
                throw ToolTipFailures.Dequeue();
            }

            ToolTips.Add(toolTip);
            ToolTipThreadIds.Add(Environment.CurrentManagedThreadId);
        }

        public void ShowBalloon(string title, string message, TrayBalloonIcon icon, int timeoutMilliseconds) {
            Record();
            if (BalloonFailure is not null) {
                throw BalloonFailure;
            }

            Balloons.Add((title, message, icon, timeoutMilliseconds));
        }

        public void Dispose() {
            Record();
            DisposeCalls++;
        }

        public void RaiseOpen() {
            OpenRequested?.Invoke(this, EventArgs.Empty);
        }

        public void RaiseMenuRequested() {
            MenuRequested?.Invoke(this, EventArgs.Empty);
        }

        public int ShowMenu(TrayMenuLayout layout) {
            ShownLayouts.Add(layout);
            OnShowMenu?.Invoke();
            if (MenuFailure is not null) {
                throw MenuFailure;
            }

            return MenuSelections.Count > 0 ? MenuSelections.Dequeue() : 0;
        }

        public void RaiseBalloonClicked() {
            BalloonClicked?.Invoke(this, EventArgs.Empty);
        }

        private void Record() {
            TotalCalls++;
            if (!dispatcher.IsInside) {
                CallsOutsideDispatcher++;
            }
        }
    }
}
