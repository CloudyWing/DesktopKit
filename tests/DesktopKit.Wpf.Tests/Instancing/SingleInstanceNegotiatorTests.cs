using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class SingleInstanceNegotiatorTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Attempt = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Retry = TimeSpan.FromMilliseconds(250);

    private FakeTimeProvider time = null!;
    private DateTimeOffset startTime;
    private List<TimeSpan> sleeps = null!;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        startTime = time.GetUtcNow();
        sleeps = [];
    }

    [Test]
    public void Negotiate_AcquireSucceedsFirst_ReturnsPrimaryWithoutSignal() {
        FakeLock instanceLock = new();
        int signalCalls = 0;

        NegotiationResult result = Negotiate(
            () => instanceLock,
            _ => {
                signalCalls++;
                return SignalResult.NoResponse;
            }
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
            Assert.That(result.InstanceLock, Is.SameAs(instanceLock));
            Assert.That(signalCalls, Is.EqualTo(0));
            Assert.That(sleeps, Is.Empty);
        }
    }

    [Test]
    public void Negotiate_AcquireFailsAndSignalAccepted_ReturnsSignaledPrimaryWithProcessId() {
        NegotiationResult result = Negotiate(() => null, _ => SignalResult.Accepted(123));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(result.ServerProcessId, Is.EqualTo(123));
            Assert.That(result.InstanceLock, Is.Null);
        }
    }

    [Test]
    public void Negotiate_SignalNoResponseThreeTimesThenAccepted_SleepsThreeTimesWithRetryInterval() {
        int signalCalls = 0;

        NegotiationResult result = Negotiate(
            () => null,
            _ => ++signalCalls <= 3 ? SignalResult.NoResponse : SignalResult.Accepted(7)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Outcome, Is.EqualTo(SingleInstanceOutcome.SignaledPrimary));
            Assert.That(sleeps, Has.Count.EqualTo(3));
            Assert.That(sleeps, Has.All.EqualTo(Retry));
        }
    }

    [Test]
    public void Negotiate_AcquireFailsTwiceThenSucceeds_ReturnsPrimary() {
        int acquireCalls = 0;
        FakeLock instanceLock = new();

        NegotiationResult result = Negotiate(
            () => ++acquireCalls <= 2 ? null : instanceLock,
            _ => SignalResult.NoResponse
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Outcome, Is.EqualTo(SingleInstanceOutcome.Primary));
            Assert.That(sleeps, Has.Count.EqualTo(2));
        }
    }

    [Test]
    public void Negotiate_SignalNeverResponds_ReturnsTimedOutAfterTimeout() {
        NegotiationResult result = Negotiate(() => null, _ => SignalResult.NoResponse);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Outcome, Is.EqualTo(SingleInstanceOutcome.TimedOut));
            Assert.That(result.InstanceLock, Is.Null);
            Assert.That(time.GetUtcNow() - startTime, Is.GreaterThanOrEqualTo(Timeout));
        }
    }

    [Test]
    public void Negotiate_BlockingSignalsAndSleeps_NeverExceedTotalTimeout() {
        List<TimeSpan> attempts = [];

        NegotiationResult result = Negotiate(
            () => null,
            attempt => {
                attempts.Add(attempt);
                time.Advance(attempt);
                return SignalResult.NoResponse;
            }
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Outcome, Is.EqualTo(SingleInstanceOutcome.TimedOut));
            Assert.That(time.GetUtcNow() - startTime, Is.LessThanOrEqualTo(Timeout));
            Assert.That(attempts, Has.All.LessThanOrEqualTo(Attempt));
            Assert.That(sleeps, Has.All.LessThanOrEqualTo(Retry));
        }
    }

    [Test]
    public void Negotiate_LastAttemptWouldCrossDeadline_ShortensAttemptToRemainingTime() {
        List<TimeSpan> attempts = [];

        SingleInstanceNegotiator.Negotiate(
            () => null,
            attempt => {
                attempts.Add(attempt);
                time.Advance(attempt);
                return SignalResult.NoResponse;
            },
            delay => {
                sleeps.Add(delay);
                time.Advance(delay);
            },
            TimeSpan.FromSeconds(3.1),
            Attempt,
            Retry,
            time
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(attempts[^1], Is.EqualTo(TimeSpan.FromMilliseconds(600)));
            Assert.That(time.GetUtcNow() - startTime, Is.LessThanOrEqualTo(TimeSpan.FromSeconds(3.1)));
        }
    }

    [Test]
    public void Negotiate_SignalUsesAttemptTimeout_PassesAttemptTimeoutToSignal() {
        List<TimeSpan> attempts = [];

        Negotiate(
            () => null,
            attempt => {
                attempts.Add(attempt);
                return SignalResult.Accepted(1);
            }
        );

        Assert.That(attempts, Is.EqualTo(new[] { Attempt }));
    }

    private NegotiationResult Negotiate(Func<ISingleInstanceLock?> tryAcquire, Func<TimeSpan, SignalResult> trySignal) {
        return SingleInstanceNegotiator.Negotiate(
            tryAcquire,
            trySignal,
            delay => {
                sleeps.Add(delay);
                time.Advance(delay);
            },
            Timeout,
            Attempt,
            Retry,
            time
        );
    }

    private sealed class FakeLock : ISingleInstanceLock {
        public void Dispose() {
        }
    }
}
