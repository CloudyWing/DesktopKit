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
            Assert.That(adapter.CreateCalls[0], Is.EqualTo(("提示", options.IconUri, (string?)null, (string?)null)));
            Assert.That(adapter.VisibleValues, Is.EqualTo(new[] { true }));
        }
    }

    [Test]
    public void TryShow_OverriddenMenuTexts_PassesOverriddenTexts() {
        TrayIconController sut = CreateSut(new TrayIconOptions { ToolTip = "T", OpenText = "Open", ExitText = "Quit" });

        sut.TryShow();

        Assert.That(adapter.CreateCalls[0], Is.EqualTo(("T", (Uri?)null, "Open", "Quit")));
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
        int exit = 0;
        int balloon = 0;
        sut.OpenRequested += (_, _) => open++;
        sut.ExitRequested += (_, _) => exit++;
        sut.BalloonClicked += (_, _) => balloon++;

        adapter.RaiseOpen();
        adapter.RaiseExit();
        adapter.RaiseBalloonClicked();

        Assert.That((open, exit, balloon), Is.EqualTo((1, 1, 1)));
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

    private TrayIconController CreateSut(TrayIconOptions? options = null) {
        return new TrayIconController(options ?? new TrayIconOptions { ToolTip = "提示" }, adapter, dispatcher, logger);
    }

    private sealed class FakeDispatcher : IUiDispatcher {
        public bool IsInside { get; private set; }

        public int InvokeCount { get; private set; }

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

        public event EventHandler? ExitRequested;

        public event EventHandler? BalloonClicked;

        public List<(string ToolTip, Uri? IconUri, string? OpenText, string? ExitText)> CreateCalls { get; } = [];

        public List<bool> VisibleValues { get; } = [];

        public List<(string Title, string Message, TrayBalloonIcon Icon, int Timeout)> Balloons { get; } = [];

        public Queue<Exception> CreateFailures { get; } = [];

        public Queue<Exception> SetVisibleFailures { get; } = [];

        public Exception? BalloonFailure { get; set; }

        public int DisposeCalls { get; private set; }

        public int TotalCalls { get; private set; }

        public int CallsOutsideDispatcher { get; private set; }

        public void Create(string toolTip, Uri? iconUri, string? openText, string? exitText) {
            Record();
            CreateCalls.Add((toolTip, iconUri, openText, exitText));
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

        public void RaiseExit() {
            ExitRequested?.Invoke(this, EventArgs.Empty);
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
