using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class SingleInstanceCoordinatorTests {
    private string appId = "";

    [SetUp]
    public void SetUp() {
        appId = "Test." + Guid.NewGuid().ToString("N");
    }

    [Test]
    public void Create_FirstInstance_ReturnsPrimary() {
        using SingleInstanceCoordinator sut = SingleInstanceCoordinator.Create(CreateOptions());

        Assert.That(sut.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
    }

    [Test]
    public void Create_SecondInstanceWhilePrimaryRuns_SignalsPrimaryAndCallsActivationHandlerOnce() {
        int calls = 0;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        primary.SetActivationHandler(() => Interlocked.Increment(ref calls));

        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(Volatile.Read(ref calls), Is.EqualTo(1));
        }
    }

    [Test]
    public void Create_ActivationBeforeHandlerSet_ReplaysOnceWhenHandlerIsSet() {
        int calls = 0;
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        primary.SetActivationHandler(() => calls++);

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(calls, Is.EqualTo(1));
        }
    }

    [Test]
    public void SetActivationHandler_NotPrimary_ThrowsInvalidOperationException() {
        using SingleInstanceCoordinator primary = SingleInstanceCoordinator.Create(CreateOptions());
        using SingleInstanceCoordinator second = SingleInstanceCoordinator.Create(CreateOptions());

        Assert.Throws<InvalidOperationException>(() => second.SetActivationHandler(() => { }));
    }

    [Test]
    public void Dispose_PrimaryDisposed_NextCreateBecomesPrimary() {
        SingleInstanceCoordinator first = SingleInstanceCoordinator.Create(CreateOptions());
        first.Dispose();

        using SingleInstanceCoordinator next = SingleInstanceCoordinator.Create(CreateOptions());

        Assert.That(next.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
    }

    [Test]
    public void TimedOutMessage_DisplayNameSet_UsesDisplayName() {
        SingleInstanceOptions options = CreateOptions();
        options.DisplayName = "範例程式";

        using SingleInstanceCoordinator sut = SingleInstanceCoordinator.Create(options);

        Assert.That(sut.TimedOutMessage, Is.EqualTo("範例程式已在執行，但目前沒有回應。請稍候再試。"));
    }

    [Test]
    public void TimedOutMessage_DisplayNameBlank_UsesAppId() {
        using SingleInstanceCoordinator sut = SingleInstanceCoordinator.Create(CreateOptions());

        Assert.That(sut.TimedOutMessage, Does.StartWith(appId));
    }

    [TestCase("")]
    [TestCase("a b")]
    [TestCase("a\b")]
    public void Create_InvalidAppId_ThrowsArgumentException(string invalidAppId) {
        SingleInstanceOptions options = CreateOptions();
        options.AppId = invalidAppId;

        Assert.Throws<ArgumentException>(() => SingleInstanceCoordinator.Create(options));
    }

    [Test]
    public void Create_ZeroNegotiationTimeout_ThrowsArgumentOutOfRangeException() {
        SingleInstanceOptions options = CreateOptions();
        options.NegotiationTimeout = TimeSpan.Zero;

        Assert.Throws<ArgumentOutOfRangeException>(() => SingleInstanceCoordinator.Create(options));
    }

    [TestCase("negotiation", 4294967295d)]
    [TestCase("negotiation", 1e14)]
    [TestCase("attempt", 4294967295d)]
    [TestCase("attempt", 1e14)]
    [TestCase("retry", 2147483648d)]
    [TestCase("retry", 4294967295d)]
    [TestCase("retry", 1e14)]
    public void Create_TimeAboveTimerLimit_ThrowsArgumentOutOfRangeException(string target, double milliseconds) {
        SingleInstanceOptions options = CreateOptions();
        TimeSpan value = TimeSpan.FromMilliseconds(milliseconds);
        switch (target) {
            case "negotiation":
                options.NegotiationTimeout = value;
                break;
            case "attempt":
                options.AttemptTimeout = value;
                break;
            default:
                options.RetryInterval = value;
                break;
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => SingleInstanceCoordinator.Create(options));
    }

    [Test]
    public void Create_TimeAtTimerLimit_ReturnsPrimary() {
        SingleInstanceOptions options = CreateOptions();
        TimeSpan limit = TimeSpan.FromMilliseconds(uint.MaxValue - 1d);
        options.NegotiationTimeout = limit;
        options.AttemptTimeout = limit;
        options.RetryInterval = TimeSpan.FromMilliseconds(int.MaxValue);

        using SingleInstanceCoordinator sut = SingleInstanceCoordinator.Create(options);

        Assert.That(sut.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
    }

    [Test]
    public void Dispose_CalledTwice_DoesNotThrow() {
        SingleInstanceCoordinator sut = SingleInstanceCoordinator.Create(CreateOptions());
        sut.Dispose();

        Assert.DoesNotThrow(sut.Dispose);
    }

    [Test]
    public void Create_NullOptions_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => SingleInstanceCoordinator.Create(null!));
    }

    private SingleInstanceOptions CreateOptions() {
        return new SingleInstanceOptions { AppId = appId };
    }
}
