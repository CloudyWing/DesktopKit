using System.Windows;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Closing;

[TestFixture]
public sealed class WindowCloseControllerExitStateTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private FakeTimeProvider time = null!;
    private ListLogger<WindowCloseControllerExitStateTests> logger = null!;
    private RecordingSurface surface = null!;
    private WindowCloseOptions options = null!;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        logger = new ListLogger<WindowCloseControllerExitStateTests>();
        surface = new RecordingSurface();
        options = new WindowCloseOptions();
    }

    [Test]
    [Apartment(ApartmentState.STA)]
    public void IsExitInProgress_NewController_IsFalse() {
        using WindowCloseController sut = new(new Window(), new WindowCloseOptions());

        Assert.That(sut.IsExitInProgress, Is.False);
    }

    [Test]
    [Apartment(ApartmentState.STA)]
    public void IsExitInProgress_AfterRequestExit_IsTrueAndReadableFromAnotherThread() {
        using WindowCloseController sut = new(new Window(), new WindowCloseOptions());

        sut.RequestExit();
        bool fromOtherThread = Task.Run(() => sut.IsExitInProgress).GetAwaiter().GetResult();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsExitInProgress, Is.True);
            Assert.That(fromOtherThread, Is.True);
        }
    }

    [Test]
    public void IsExitRequestedOrClosing_Initial_IsFalse() {
        CloseCoordinator sut = CreateSut();

        Assert.That(sut.IsExitRequestedOrClosing, Is.False);
    }

    [Test]
    public void IsExitRequestedOrClosing_AfterRequestExit_IsTrue() {
        CloseCoordinator sut = CreateSut();

        sut.RequestExit();

        Assert.That(sut.IsExitRequestedOrClosing, Is.True);
    }

    [Test]
    public void IsExitRequestedOrClosing_ShutdownInProgress_IsTrue() {
        options.ShutdownAsync = token => Task.Delay(Timeout.InfiniteTimeSpan, token);
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();

        Assert.That(sut.IsExitRequestedOrClosing, Is.True);
    }

    [Test]
    public void IsExitRequestedOrClosing_CloseAllowedAfterShutdown_IsTrue() {
        options.ShutdownAsync = _ => Task.CompletedTask;
        CloseCoordinator sut = CreateSut();

        sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.RequestCloseCalls, Is.EqualTo(1));
            Assert.That(sut.IsExitRequestedOrClosing, Is.True);
        }
    }

    [Test]
    public async Task IsExitRequestedOrClosing_ShutdownTimesOutAndWindowRestored_IsFalseAsync() {
        options.ShutdownTimeout = TimeSpan.FromSeconds(30);
        options.ShutdownAsync = token => Task.Delay(Timeout.InfiniteTimeSpan, token);
        CloseCoordinator sut = CreateSut();
        sut.RequestExit();
        sut.OnClosing();
        bool duringShutdown = sut.IsExitRequestedOrClosing;

        time.Advance(TimeSpan.FromSeconds(30));
        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(duringShutdown, Is.True);
            Assert.That(sut.IsExitRequestedOrClosing, Is.False);
        }
    }

    [Test]
    public async Task IsExitRequestedOrClosing_ShutdownFailsAndWindowRestored_IsFalseAsync() {
        options.ShutdownAsync = _ => Task.FromException(new InvalidOperationException("failed"));
        CloseCoordinator sut = CreateSut();
        sut.RequestExit();
        sut.OnClosing();

        await surface.NoticeShown.Task.WaitAsync(WaitLimit);

        Assert.That(sut.IsExitRequestedOrClosing, Is.False);
    }

    [Test]
    public void IsExitRequestedOrClosing_MinimizeToTrayWithoutExitRequest_IsFalse() {
        options.Behavior = CloseBehavior.MinimizeToTray;
        CloseCoordinator sut = CreateSut(() => true);

        sut.OnClosing();

        using (Assert.EnterMultipleScope()) {
            Assert.That(surface.HideCalls, Is.EqualTo(1));
            Assert.That(sut.IsExitRequestedOrClosing, Is.False);
        }
    }

    private CloseCoordinator CreateSut(Func<bool>? tryShowTray = null) {
        return new CloseCoordinator(surface, tryShowTray, options, time, logger);
    }

    private sealed class RecordingSurface : ICloseSurface {
        public int HideCalls { get; private set; }

        public int RequestCloseCalls { get; private set; }

        public TaskCompletionSource NoticeShown { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Hide() {
            HideCalls++;
        }

        public void Show() {
        }

        public void RequestClose() {
            RequestCloseCalls++;
        }

        public void Post(Action action) {
            action();
        }

        public void ShowNotice(string message, string? title) {
            NoticeShown.TrySetResult();
        }
    }
}
