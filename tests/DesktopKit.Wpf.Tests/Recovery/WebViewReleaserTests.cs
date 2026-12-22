using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewReleaserTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private FakeTimeProvider time = null!;
    private ListLogger<WebViewReleaserTests> logger = null!;
    private List<string> calls = null!;
    private WebViewReleaser sut = null!;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        logger = new ListLogger<WebViewReleaserTests>();
        calls = [];
        sut = new WebViewReleaser(Timeout, time, logger);
    }

    [Test]
    public async Task ReleaseAsync_DisposeCompletesInTime_DoesNotForceDisposeAndRemovesOnceAsync() {
        await sut.ReleaseAsync(() => ValueTask.CompletedTask, ForceDispose, Remove);

        Assert.That(calls, Is.EqualTo(new[] { "Remove" }));
    }

    [Test]
    public async Task ReleaseAsync_DisposeNeverCompletes_ForceDisposesOnceThenRemovesAfterTimeoutAsync() {
        TaskCompletionSource never = new();

        Task release = sut.ReleaseAsync(() => new ValueTask(never.Task), ForceDispose, Remove);
        time.Advance(TimeSpan.FromSeconds(4.9));
        Assert.That(release.IsCompleted, Is.False);
        time.Advance(TimeSpan.FromSeconds(0.1));
        await release.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(calls, Is.EqualTo(new[] { "ForceDispose", "Remove" }));
    }

    [Test]
    public async Task ReleaseAsync_DisposeFaultsAfterTimeout_ObservesFaultAndLogsWarningAsync() {
        TaskCompletionSource never = new();
        Task release = sut.ReleaseAsync(() => new ValueTask(never.Task), ForceDispose, Remove);
        time.Advance(Timeout);
        await release.WaitAsync(Timeout);

        never.SetException(new InvalidOperationException("late"));

        bool isLogged = SpinWait.SpinUntil(
            () => logger.Entries.Any(entry => entry.EventId.Id == 4137),
            Timeout
        );
        using (Assert.EnterMultipleScope()) {
            Assert.That(isLogged, Is.True);
            Assert.That(logger.Entries.Single(entry => entry.EventId.Id == 4137).Exception, Is.InstanceOf<InvalidOperationException>());
            Assert.That(calls, Is.EqualTo(new[] { "ForceDispose", "Remove" }));
        }
    }

    [Test]
    public async Task ReleaseAsync_DisposeCompletesAfterTimeoutWithoutFault_DoesNotLogObservedFaultAsync() {
        TaskCompletionSource never = new();
        Task release = sut.ReleaseAsync(() => new ValueTask(never.Task), ForceDispose, Remove);
        time.Advance(Timeout);
        await release.WaitAsync(Timeout);

        never.SetResult();
        await never.Task;

        Assert.That(logger.Entries.Any(entry => entry.EventId.Id == 4137), Is.False);
    }

    [Test]
    public async Task ReleaseAsync_DisposeThrows_ForceDisposesAndRemovesAsync() {
        await sut.ReleaseAsync(() => throw new InvalidOperationException("boom"), ForceDispose, Remove);

        using (Assert.EnterMultipleScope()) {
            Assert.That(calls, Is.EqualTo(new[] { "ForceDispose", "Remove" }));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task ReleaseAsync_DisposeFaultsAfterReturningTask_ForceDisposesAndRemovesAsync() {
        await sut.ReleaseAsync(() => new ValueTask(Task.FromException(new InvalidOperationException("boom"))), ForceDispose, Remove);

        Assert.That(calls, Is.EqualTo(new[] { "ForceDispose", "Remove" }));
    }

    [Test]
    public async Task ReleaseAsync_ForceDisposeThrows_LogsOneWarningAndStillRemovesAsync() {
        await sut.ReleaseAsync(
            () => throw new InvalidOperationException("boom"),
            () => throw new InvalidOperationException("force"),
            Remove
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(calls, Is.EqualTo(new[] { "Remove" }));
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4136), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task ReleaseAsync_ForceDisposeFindsNoControl_LogsWarningAndStillRemovesAsync() {
        await sut.ReleaseAsync(() => throw new InvalidOperationException("boom"), () => false, Remove);

        using (Assert.EnterMultipleScope()) {
            Assert.That(calls, Is.EqualTo(new[] { "Remove" }));
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4135), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task ReleaseAsync_NullDelegate_ThrowsArgumentNullExceptionAsync() {
        await Assert.ThrowsAsync<ArgumentNullException>(() => sut.ReleaseAsync(null!, ForceDispose, Remove));
    }

    private bool ForceDispose() {
        calls.Add("ForceDispose");
        return true;
    }

    private void Remove() {
        calls.Add("Remove");
    }
}
