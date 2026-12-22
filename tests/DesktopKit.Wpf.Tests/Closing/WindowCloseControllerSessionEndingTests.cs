using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Closing;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class WindowCloseControllerSessionEndingTests {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SessionTimeout = TimeSpan.FromSeconds(4);

    private FakeTimeProvider time = null!;
    private ListLogger<WindowCloseController> logger = null!;
    private BusyCoordinator busy = null!;
    private WindowCloseOptions options = null!;
    private Action<CancelEventArgs>? sessionEnding;
    private int subscribeCalls;
    private int unsubscribeCalls;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        logger = new ListLogger<WindowCloseController>();
        busy = new BusyCoordinator();
        options = new WindowCloseOptions {
            BusyCoordinator = busy,
            SessionEndingShutdownTimeout = SessionTimeout
        };
        sessionEnding = null;
        subscribeCalls = 0;
        unsubscribeCalls = 0;
    }

    [Test]
    public void Constructor_SessionEndingTimeoutNull_DoesNotSubscribe() {
        options.SessionEndingShutdownTimeout = null;

        using WindowCloseController sut = CreateSut();

        Assert.That(subscribeCalls, Is.EqualTo(0));
    }

    [Test]
    public void Constructor_SubscriptionUnavailable_LogsAndDoesNotThrow() {
        using WindowCloseController sut = new(new Window(), options, null, logger, time, (_, _) => null);

        Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4414), Is.EqualTo(1));
    }

    [Test]
    public void TrySubscribe_DispatcherWithoutOwningApplication_ReturnsNull() {
        IDisposable? result = null;
        Exception? failure = null;
        Thread thread = new(() => {
            try {
                result = SessionEndingSubscription.TrySubscribe(Dispatcher.CurrentDispatcher, _ => { });
            } catch (Exception exception) {
                failure = exception;
            } finally {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);

        thread.Start();
        thread.Join();

        using (Assert.EnterMultipleScope()) {
            Assert.That(failure, Is.Null);
            Assert.That(result, Is.Null);
        }
    }

    [Test]
    public void SessionEnding_ShutdownResumesOnUiThread_CompletesBeforeHandlerReturns() {
        Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        bool isFinished = false;
        options.ShutdownAsync = async token => {
            await Task.Delay(TimeSpan.FromMilliseconds(20), token);
            await dispatcher.InvokeAsync(() => isFinished = true);
        };
        using WindowCloseController sut = CreateSut();

        sessionEnding!(new CancelEventArgs());

        Assert.That(isFinished, Is.True);
    }

    [Test]
    public void SessionEnding_ExceedsTimeout_ReturnsWithoutCancellingSessionEnd() {
        options.ShutdownAsync = _ => new TaskCompletionSource().Task;
        using WindowCloseController sut = CreateSut();
        _ = Dispatcher.CurrentDispatcher.BeginInvoke(() => time.Advance(SessionTimeout));
        CancelEventArgs e = new();

        sessionEnding!(e);

        using (Assert.EnterMultipleScope()) {
            Assert.That(e.Cancel, Is.False);
            Assert.That(sut.IsExitInProgress, Is.True);
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4412), Is.EqualTo(1));
        }
    }

    [Test]
    public void SessionEnding_AlreadyCancelled_DoesNothing() {
        using WindowCloseController sut = CreateSut();

        sessionEnding!(new CancelEventArgs(true));

        using (Assert.EnterMultipleScope()) {
            Assert.That(busy.IsAccepting, Is.True);
            Assert.That(sut.IsExitInProgress, Is.False);
        }
    }

    [Test]
    public void SessionEnding_CancelledByLaterHandlerAfterDelay_ResumesAccepting() {
        using WindowCloseController sut = CreateSut();
        CancelEventArgs e = new();
        sessionEnding!(e);
        // 模擬後續處理常式開著提示框：訊息迴圈繼續執行而 Cancel 尚未設定。
        Pump(TimeSpan.FromMilliseconds(400), () => false);
        bool acceptingBeforeCancel = busy.IsAccepting;

        e.Cancel = true;
        Pump(WaitLimit, () => busy.IsAccepting);

        using (Assert.EnterMultipleScope()) {
            Assert.That(acceptingBeforeCancel, Is.False);
            Assert.That(busy.IsAccepting, Is.True);
            Assert.That(sut.IsExitInProgress, Is.False);
        }
    }

    [Test]
    public void SessionEnding_CancelledThenWindowClosedImmediately_RunsNormalCloseFlow() {
        int shutdownCalls = 0;
        TaskCompletionSource secondShutdown = new();
        options.ShutdownAsync = _ => ++shutdownCalls == 1 ? Task.CompletedTask : secondShutdown.Task;
        Window window = new();
        bool isClosed = false;
        window.Closed += (_, _) => isClosed = true;
        using WindowCloseController sut = CreateSut(window);
        CancelEventArgs e = new();
        sessionEnding!(e);

        e.Cancel = true;
        window.Close();

        using (Assert.EnterMultipleScope()) {
            Assert.That(isClosed, Is.False);
            Assert.That(shutdownCalls, Is.EqualTo(2));
        }
    }

    [Test]
    public void SessionEnding_CancelledThenDisposedImmediately_ResumesAccepting() {
        WindowCloseController sut = CreateSut();
        CancelEventArgs e = new();
        sessionEnding!(e);
        e.Cancel = true;

        sut.Dispose();

        Assert.That(busy.IsAccepting, Is.True);
    }

    [Test]
    public void Dispose_Subscribed_UnsubscribesAndIgnoresLaterSessionEnding() {
        WindowCloseController sut = CreateSut();

        sut.Dispose();
        sessionEnding!(new CancelEventArgs());

        using (Assert.EnterMultipleScope()) {
            Assert.That(unsubscribeCalls, Is.EqualTo(1));
            Assert.That(busy.IsAccepting, Is.True);
        }
    }

    private static void Pump(TimeSpan limit, Func<bool> isDone) {
        DispatcherFrame frame = new();
        Stopwatch stopwatch = Stopwatch.StartNew();
        DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) => {
            if (isDone() || stopwatch.Elapsed >= limit) {
                timer.Stop();
                frame.Continue = false;
            }
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private WindowCloseController CreateSut(Window? window = null) {
        return new WindowCloseController(window ?? new Window(), options, null, logger, time, (_, handler) => {
            subscribeCalls++;
            sessionEnding = handler;
            return new Subscription(() => unsubscribeCalls++);
        });
    }

    private sealed class Subscription : IDisposable {
        private readonly Action onDispose;

        public Subscription(Action onDispose) {
            this.onDispose = onDispose;
        }

        public void Dispose() {
            onDispose();
        }
    }
}
