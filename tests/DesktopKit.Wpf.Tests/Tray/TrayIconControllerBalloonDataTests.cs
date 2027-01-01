using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

[TestFixture]
public sealed class TrayIconControllerBalloonDataTests {
    private FakeAdapter adapter = null!;
    private TrayIconController sut = null!;
    private List<string> order = null!;
    private List<TrayBalloonActivatedEventArgs> activations = null!;

    [SetUp]
    public void SetUp() {
        adapter = new FakeAdapter();
        sut = new TrayIconController(
            new TrayIconOptions { ToolTip = "提示" },
            adapter,
            new FakeDispatcher(),
            new ListLogger<TrayIconControllerBalloonDataTests>()
        );
        order = [];
        activations = [];
        sut.BalloonClicked += (_, _) => order.Add("Clicked");
        sut.BalloonActivated += (_, e) => {
            order.Add("Activated");
            activations.Add(e);
        };
        sut.TryShow();
    }

    [TearDown]
    public void TearDown() {
        sut.Dispose();
    }

    [Test]
    public void TryShowBalloon_WithData_ClickRaisesBalloonClickedThenBalloonActivatedWithDataAndTagged() {
        sut.TryShowBalloon("標題", "內容", StatusKind.Info, "account:1", true);

        adapter.RaiseBalloonClicked();

        using (Assert.EnterMultipleScope()) {
            Assert.That(order, Is.EqualTo(new[] { "Clicked", "Activated" }));
            Assert.That(activations.Single().Data, Is.EqualTo("account:1"));
            Assert.That(activations.Single().IsTagged, Is.True);
        }
    }

    [Test]
    public void TryShowBalloon_WithNullDataOverload_ClickRaisesActivatedTaggedWithNullData() {
        sut.TryShowBalloon("標題", "內容", StatusKind.Info, null, true);

        adapter.RaiseBalloonClicked();

        using (Assert.EnterMultipleScope()) {
            Assert.That(activations.Single().Data, Is.Null);
            Assert.That(activations.Single().IsTagged, Is.True);
        }
    }

    [Test]
    public void TryShowBalloon_SecondBalloonReplacesFirst_ClickReturnsSecondData() {
        sut.TryShowBalloon("一", "一", StatusKind.Info, "first", true);
        sut.TryShowBalloon("二", "二", StatusKind.Info, "second", true);

        adapter.RaiseBalloonClicked();

        Assert.That(activations.Single().Data, Is.EqualTo("second"));
    }

    [Test]
    public void BalloonClicked_AfterClick_DataIsClearedSecondClickIsNotTagged() {
        sut.TryShowBalloon("標題", "內容", StatusKind.Info, "account:1", true);

        adapter.RaiseBalloonClicked();
        adapter.RaiseBalloonClicked();

        using (Assert.EnterMultipleScope()) {
            Assert.That(activations, Has.Count.EqualTo(2));
            Assert.That(activations[1].IsTagged, Is.False);
            Assert.That(activations[1].Data, Is.Null);
        }
    }

    [Test]
    public void TryShowBalloon_Failure_KeepsPreviousStateAndReturnsFalse() {
        sut.TryShowBalloon("一", "一", StatusKind.Info, "first", true);
        adapter.BalloonFailure = new InvalidOperationException("boom");

        bool result = sut.TryShowBalloon("二", "二", StatusKind.Info, "second", true);
        adapter.BalloonFailure = null;
        adapter.RaiseBalloonClicked();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(activations.Single().Data, Is.EqualTo("first"));
        }
    }

    [Test]
    public void Hide_ClearsRememberedBalloon() {
        sut.TryShowBalloon("標題", "內容", StatusKind.Info, "account:1", true);

        sut.Hide();
        adapter.RaiseBalloonClicked();

        using (Assert.EnterMultipleScope()) {
            Assert.That(activations.Single().IsTagged, Is.False);
            Assert.That(activations.Single().Data, Is.Null);
        }
    }

    [Test]
    public void Dispose_ClearsRememberedBalloon() {
        sut.TryShowBalloon("標題", "內容", StatusKind.Info, "account:1", true);

        sut.Dispose();
        adapter.RaiseBalloonClicked();

        Assert.That(activations, Is.Empty);
    }

    [Test]
    public void TryShowBalloon_ThreeParameterOverload_ClickRaisesActivatedUntaggedWithNullData() {
        sut.TryShowBalloon("標題", "內容", StatusKind.Warning);

        adapter.RaiseBalloonClicked();

        using (Assert.EnterMultipleScope()) {
            Assert.That(order, Is.EqualTo(new[] { "Clicked", "Activated" }));
            Assert.That(activations.Single().IsTagged, Is.False);
            Assert.That(activations.Single().Data, Is.Null);
            Assert.That(adapter.Balloons.Single().Icon, Is.EqualTo(TrayBalloonIcon.Warning));
        }
    }

    [Test]
    public void TryShowBalloon_ThreeParameterAfterDataBalloon_ClearsPreviousData() {
        sut.TryShowBalloon("一", "一", StatusKind.Info, "first", true);
        sut.TryShowBalloon("二", "二", StatusKind.Info);

        adapter.RaiseBalloonClicked();

        using (Assert.EnterMultipleScope()) {
            Assert.That(activations.Single().IsTagged, Is.False);
            Assert.That(activations.Single().Data, Is.Null);
        }
    }

    private sealed class FakeDispatcher : IUiDispatcher {
        public bool HasShutdownStarted => false;

        public void Invoke(Action action) {
            action();
        }

        public T Invoke<T>(Func<T> function) {
            return function();
        }
    }

    private sealed class FakeAdapter : ITrayIconAdapter {
        public event EventHandler? OpenRequested {
            add { }
            remove { }
        }

        public event EventHandler? MenuRequested {
            add { }
            remove { }
        }

        public event EventHandler? BalloonClicked;

        public List<(string Title, string Message, TrayBalloonIcon Icon, int Timeout)> Balloons { get; } = [];

        public Exception? BalloonFailure { get; set; }

        public void RaiseBalloonClicked() {
            BalloonClicked?.Invoke(this, EventArgs.Empty);
        }

        public void Create(string toolTip, Uri? iconUri) {
        }

        public int ShowMenu(TrayMenuLayout layout) {
            return 0;
        }

        public void SetVisible(bool isVisible) {
        }

        public void SetToolTip(string toolTip) {
        }

        public void ShowBalloon(string title, string message, TrayBalloonIcon icon, int timeoutMilliseconds) {
            if (BalloonFailure is not null) {
                throw BalloonFailure;
            }

            Balloons.Add((title, message, icon, timeoutMilliseconds));
        }

        public void Dispose() {
        }
    }
}
