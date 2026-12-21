using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class SingleInstanceCoordinatorArgumentsTests {
    private string appId = "";

    [SetUp]
    public void SetUp() {
        appId = "Test." + Guid.NewGuid().ToString("N");
    }

    [Test]
    public void Create_SecondInstanceWithArguments_PrimaryEventReceivesArguments() {
        List<ActivationRequestedEventArgs> received = [];
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        primary.ActivationRequested += (_, e) => received.Add(e);

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions("--route=/a", "a b"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].Arguments, Is.EqualTo(new[] { "--route=/a", "a b" }));
            Assert.That(received[0].IsTruncated, Is.False);
        }
    }

    [Test]
    public void Create_SecondInstanceWithoutArguments_PrimaryEventReceivesEmptyArguments() {
        List<ActivationRequestedEventArgs> received = [];
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        primary.ActivationRequested += (_, e) => received.Add(e);

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].Arguments, Is.Empty);
            Assert.That(received[0].IsTruncated, Is.False);
        }
    }

    [Test]
    public void Create_ArgumentsBeforeSubscribe_ReplaysInOrderOnFirstSubscription() {
        List<string> received = [];
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        using SingleInstanceCoordinator first = SingleInstanceCoordinator.Create(CreateOptions("first"));
        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions("second"));

        primary.ActivationRequested += (_, e) => received.Add(e.Arguments[0]);

        Assert.That(received, Is.EqualTo(new[] { "first", "second" }));
    }

    [Test]
    public void ActivationRequested_NotPrimary_AddThrowsInvalidOperationException() {
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        Assert.Throws<InvalidOperationException>(() => second.ActivationRequested += (_, _) => { });
    }

    [Test]
    public void SetActivationHandlerAndEvent_BothAreInvoked() {
        int handlerCalls = 0;
        int eventCalls = 0;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        primary.SetActivationHandler(() => Interlocked.Increment(ref handlerCalls));
        primary.ActivationRequested += (_, _) => Interlocked.Increment(ref eventCalls);

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(Volatile.Read(ref handlerCalls), Is.EqualTo(1));
            Assert.That(Volatile.Read(ref eventCalls), Is.EqualTo(1));
        }
    }

    [Test]
    public void SetActivationHandler_CalledTwice_ReplacesPreviousHandler() {
        int firstCalls = 0;
        int secondCalls = 0;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        primary.SetActivationHandler(() => Interlocked.Increment(ref firstCalls));
        primary.SetActivationHandler(() => Interlocked.Increment(ref secondCalls));

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(Volatile.Read(ref firstCalls), Is.EqualTo(0));
            Assert.That(Volatile.Read(ref secondCalls), Is.EqualTo(1));
        }
    }

    [Test]
    public void ActivationRequested_OneHandlerThrows_OtherHandlerStillCalledAndErrorLogged() {
        ListLogger<SingleInstanceCoordinator> logger = new();
        int otherCalls = 0;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions(), logger);
        primary.ActivationRequested += (_, _) => throw new InvalidOperationException("boom");
        primary.ActivationRequested += (_, _) => Interlocked.Increment(ref otherCalls);

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(Volatile.Read(ref otherCalls), Is.EqualTo(1));
            Assert.That(logger.Entries.Any(entry => entry.EventId.Id == 4203 && entry.Exception is not null), Is.True);
        }
    }

    [Test]
    public void ActivationRequested_LiveRequest_IsRaisedOnPipeThreadNotSubscribingThread() {
        int subscribingThread = Environment.CurrentManagedThreadId;
        int raisedThread = -1;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        primary.ActivationRequested += (_, _) => Volatile.Write(ref raisedThread, Environment.CurrentManagedThreadId);

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        int observedThread = Volatile.Read(ref raisedThread);
        using (Assert.EnterMultipleScope()) {
            Assert.That(observedThread, Is.Not.EqualTo(-1));
            Assert.That(observedThread, Is.Not.EqualTo(subscribingThread));
        }
    }

    [Test]
    public void ActivationRequested_ReplayRequest_RunsOnSubscribingThread() {
        int subscribingThread = Environment.CurrentManagedThreadId;
        int raisedThread = -1;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        primary.ActivationRequested += (_, _) => Volatile.Write(ref raisedThread, Environment.CurrentManagedThreadId);

        Assert.That(Volatile.Read(ref raisedThread), Is.EqualTo(subscribingThread));
    }

    [Test]
    public void Create_ArgumentsOverLimit_SecondInstanceLogsWarningWithoutContentAndPrimaryReceivesTruncated() {
        ListLogger<SingleInstanceCoordinator> logger = new();
        List<ActivationRequestedEventArgs> received = [];
        string[] arguments = [.. Enumerable.Range(0, 40).Select(i => "secret-token-" + i)];
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        primary.ActivationRequested += (_, e) => received.Add(e);

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions(arguments), logger);

        IReadOnlyList<ListLogger<SingleInstanceCoordinator>.LogEntry> warnings = logger.Of(LogLevel.Warning);
        using (Assert.EnterMultipleScope()) {
            Assert.That(received, Has.Count.EqualTo(1));
            Assert.That(received[0].Arguments, Has.Count.EqualTo(32));
            Assert.That(received[0].IsTruncated, Is.True);
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(warnings[0].EventId.Id, Is.EqualTo(4205));
            Assert.That(warnings[0].Message, Does.Contain("40").And.Contain("32"));
            Assert.That(warnings[0].Message, Does.Not.Contain("secret-token"));
        }
    }

    [Test]
    public void Create_NullElementInArguments_ThrowsArgumentException() {
        SingleInstanceOptions options = CreateOptions();
        options.ActivationArguments = new string?[] { "a", null }!;

        Assert.Throws<ArgumentException>(() => SingleInstanceCoordinator.Create(options));
    }

    [Test]
    public void ActivationRequested_UnsubscribeLast_QueuesLaterRequests() {
        List<string> first = [];
        List<string> later = [];
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        EventHandler<ActivationRequestedEventArgs> handler = (_, e) => first.Add(e.Arguments[0]);
        primary.ActivationRequested += handler;
        primary.ActivationRequested -= handler;

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions("queued"));
        primary.ActivationRequested += (_, e) => later.Add(e.Arguments[0]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.Empty);
            Assert.That(later, Is.EqualTo(new[] { "queued" }));
        }
    }

    [Test]
    public void ActivationRequested_ConcurrentSubscribeAndUnsubscribe_LeavesRelayConsistent() {
        List<string> received = [];
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());

        Parallel.For(0, 400, _ => {
            EventHandler<ActivationRequestedEventArgs> handler = (_, _) => { };
            primary.ActivationRequested += handler;
            primary.ActivationRequested -= handler;
        });
        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions("after"));
        primary.ActivationRequested += (_, e) => received.Add(e.Arguments[0]);

        // 全部取消訂閱後到達的要求必須排入佇列，直到下一次訂閱才送達一次。
        Assert.That(received, Is.EqualTo(new[] { "after" }));
    }

    [Test]
    public void SetActivationHandler_ReplacedFromWithinHandler_NextRequestReachesOnlyNewHandler() {
        int firstCalls = 0;
        int secondCalls = 0;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        primary.SetActivationHandler(() => {
            Interlocked.Increment(ref firstCalls);
            primary.SetActivationHandler(() => Interlocked.Increment(ref secondCalls));
        });

        using SingleInstanceCoordinator first = SingleInstanceCoordinator.Create(CreateOptions("first"));
        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions("second"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(Volatile.Read(ref firstCalls), Is.EqualTo(1));
            Assert.That(Volatile.Read(ref secondCalls), Is.EqualTo(1));
        }
    }

    [Test]
    public void SetActivationHandler_ReplacedBetweenRequests_InvokesOldHandlerOnceAndNewHandlerOnce() {
        int oldCalls = 0;
        int newCalls = 0;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());
        primary.SetActivationHandler(() => Interlocked.Increment(ref oldCalls));

        primary.SetActivationHandler(() => Interlocked.Increment(ref newCalls));
        using SingleInstanceCoordinator third = SingleInstanceCoordinator.Create(CreateOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(Volatile.Read(ref oldCalls), Is.EqualTo(1));
            Assert.That(Volatile.Read(ref newCalls), Is.EqualTo(1));
        }
    }

    [Test]
    public void ActivationRequested_ReplayHandlerWaitsForAnotherThreadToUnsubscribe_DoesNotDeadlock() {
        bool unsubscribeCompleted = false;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        using SingleInstanceCoordinator queued = SingleInstanceCoordinator.Create(CreateOptions("queued"));

        // 補送在訂閱的執行緒上同步呼叫處理常式；處理常式等待另一個執行緒增減訂閱時，補送不能持有訂閱用的鎖。
        primary.ActivationRequested += (_, _) => {
            unsubscribeCompleted = Task.Run(() => primary.ActivationRequested -= IgnoreRequest).Wait(TimeSpan.FromSeconds(2));
        };

        Assert.That(unsubscribeCompleted, Is.True);
    }

    private static void IgnoreRequest(object? sender, ActivationRequestedEventArgs e) {
    }

    private SingleInstanceOptions CreateOptions(params string[] arguments) {
        return new SingleInstanceOptions {
            AppId = appId,
            ActivationArguments = arguments.Length == 0 ? null : arguments,
            NegotiationTimeout = TimeSpan.FromSeconds(5),
            AttemptTimeout = TimeSpan.FromSeconds(2)
        };
    }
}
