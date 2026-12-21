using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

[TestFixture]
public sealed class TrayUserNotificationServiceTests {
    private FakeBalloonTray tray = null!;

    [SetUp]
    public void SetUp() {
        tray = new FakeBalloonTray { IsVisible = true };
    }

    [Test]
    public void TryShow_IconVisible_ForwardsTitleMessageKindAndDataToTrayAsTagged() {
        TrayUserNotificationService sut = new(tray);

        bool result = sut.TryShow(new UserNotification("標題", "內容") { Kind = StatusKind.Error, Data = "account:1" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(tray.Shown.Single(), Is.EqualTo(("標題", "內容", StatusKind.Error, (string?)"account:1")));
        }
    }

    [Test]
    public void TryShow_NullData_StillUsesTaggedOverload() {
        TrayUserNotificationService sut = new(tray);

        sut.TryShow(new UserNotification("標題", "內容"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(tray.Shown, Has.Count.EqualTo(1));
            Assert.That(tray.Shown[0].Data, Is.Null);
        }
    }

    [Test]
    public void Clicked_TaggedActivation_RaisesWithData() {
        TrayUserNotificationService sut = new(tray);
        List<string?> received = [];
        sut.Clicked += (_, e) => received.Add(e.Data);

        tray.Raise("account:1", true);

        Assert.That(received, Is.EqualTo(new[] { "account:1" }));
    }

    [Test]
    public void Clicked_MultipleSubscribers_AllCalled() {
        TrayUserNotificationService sut = new(tray);
        int first = 0;
        int second = 0;
        sut.Clicked += (_, _) => first++;
        sut.Clicked += (_, _) => second++;

        tray.Raise(null, true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(1));
            Assert.That(second, Is.EqualTo(1));
        }
    }

    [Test]
    public void TryShow_IconHiddenAndShowIfHiddenTrue_ShowsIconThenBalloon() {
        tray.IsVisible = false;
        tray.ShowSucceeds = true;
        TrayUserNotificationService sut = new(tray, new TrayNotificationOptions { ShowTrayIconIfHidden = true });

        bool result = sut.TryShow(new UserNotification("標題", "內容"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(tray.ShowCalls, Is.EqualTo(1));
            Assert.That(tray.Shown, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void Dispose_UnsubscribesFromTray() {
        TrayUserNotificationService sut = new(tray);

        sut.Dispose();

        Assert.That(tray.SubscriberCount, Is.EqualTo(0));
    }

    [Test]
    public void TryShow_IconHiddenAndShowIfHiddenFalse_ReturnsFalseAndDoesNotShowIconAndLogsEvent4801() {
        tray.IsVisible = false;
        ListLogger<TrayUserNotificationService> logger = new();
        TrayUserNotificationService sut = new(tray, null, logger);

        bool result = sut.TryShow(new UserNotification("標題", "內容"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(tray.ShowCalls, Is.EqualTo(0));
            Assert.That(tray.Shown, Is.Empty);
            Assert.That(logger.Of(LogLevel.Debug).Count(entry => entry.EventId.Id == 4801), Is.EqualTo(1));
        }
    }

    [Test]
    public void TryShow_IconHiddenAndShowIconFails_ReturnsFalse() {
        tray.IsVisible = false;
        tray.ShowSucceeds = false;
        TrayUserNotificationService sut = new(tray, new TrayNotificationOptions { ShowTrayIconIfHidden = true });

        bool result = sut.TryShow(new UserNotification("標題", "內容"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(tray.Shown, Is.Empty);
        }
    }

    [Test]
    public void TryShow_NullNotification_ThrowsArgumentNullException() {
        TrayUserNotificationService sut = new(tray);

        Assert.Throws<ArgumentNullException>(() => sut.TryShow(null!));
    }

    [Test]
    public void Clicked_UntaggedActivation_IsNotRaised() {
        TrayUserNotificationService sut = new(tray);
        int raised = 0;
        sut.Clicked += (_, _) => raised++;

        tray.Raise(null, false);

        Assert.That(raised, Is.EqualTo(0));
    }

    [Test]
    public void Clicked_SubscriberThrows_OtherStillCalledAndWarningLogged() {
        ListLogger<TrayUserNotificationService> logger = new();
        TrayUserNotificationService sut = new(tray, null, logger);
        int called = 0;
        sut.Clicked += (_, _) => throw new InvalidOperationException("boom");
        sut.Clicked += (_, _) => called++;

        tray.Raise("x", true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(called, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4802), Is.EqualTo(1));
        }
    }

    [Test]
    public void Clicked_AfterDispose_IsNotRaised() {
        TrayUserNotificationService sut = new(tray);
        int raised = 0;
        sut.Clicked += (_, _) => raised++;

        sut.Dispose();
        tray.Raise("x", true);

        Assert.That(raised, Is.EqualTo(0));
    }

    [Test]
    public void Constructor_NullTrayIconService_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => new TrayUserNotificationService((TrayIconService)null!));
    }

    private sealed class FakeBalloonTray : IBalloonTray {
        private EventHandler<TrayBalloonActivatedEventArgs>? activated;

        public event EventHandler<TrayBalloonActivatedEventArgs>? BalloonActivated {
            add => activated += value;
            remove => activated -= value;
        }

        public bool IsVisible { get; set; }

        public bool ShowSucceeds { get; set; }

        public int ShowCalls { get; private set; }

        public int SubscriberCount => activated?.GetInvocationList().Length ?? 0;

        public List<(string Title, string Message, StatusKind Kind, string? Data)> Shown { get; } = [];

        public bool TryShow() {
            ShowCalls++;
            IsVisible = ShowSucceeds;
            return ShowSucceeds;
        }

        public bool TryShowBalloon(string title, string message, StatusKind kind, string? data) {
            Shown.Add((title, message, kind, data));
            return true;
        }

        public void Raise(string? data, bool isTagged) {
            activated?.Invoke(this, new TrayBalloonActivatedEventArgs(data, isTagged));
        }
    }
}
