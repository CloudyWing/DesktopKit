using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Wpf.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewRouteRestorerTests {
    private static readonly IServiceProvider EmptyProvider = new EmptyServiceProvider();

    private SignalingTimeProvider time = null!;
    private DateTimeOffset startTime;
    private ListLogger<WebViewRouteRestorerTests> logger = null!;
    private List<string> navigations = null!;
    private WebViewRouteRestorer sut = null!;

    [SetUp]
    public void SetUp() {
        time = new SignalingTimeProvider();
        startTime = time.GetUtcNow();
        logger = new ListLogger<WebViewRouteRestorerTests>();
        navigations = [];
        sut = new WebViewRouteRestorer(time, logger, (_, route) => navigations.Add(route));
    }

    [TestCase("orders?id=1", "orders?id=1")]
    [TestCase("a/b", "a/b")]
    public void Normalize_RelativeRoute_ReturnsSameRoute(string route, string expected) {
        Assert.That(WebViewRoute.Normalize(route), Is.EqualTo(expected));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("https://x.test/a")]
    [TestCase("a?next=https://x.test")]
    public void Normalize_NullEmptyOrAbsoluteRoute_ReturnsNull(string? route) {
        Assert.That(WebViewRoute.Normalize(route), Is.Null);
    }

    [Test]
    public async Task RestoreAsync_DispatchFalseTwiceThenTrue_NavigatesOnceAndReturnsTrueAsync() {
        int calls = 0;

        Task<bool> restore = sut.RestoreAsync(
            "orders?id=1",
            work => {
                if (++calls <= 2) {
                    return Task.FromResult(false);
                }

                work(EmptyProvider);
                return Task.FromResult(true);
            },
            () => true
        );
        await time.AdvanceUntilCompletedAsync(restore);
        bool result = await restore;

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(navigations, Is.EqualTo(new[] { "orders?id=1" }));
        }
    }

    [Test]
    public async Task RestoreAsync_DispatchAlwaysFalse_ReturnsFalseAfterFiftyAttemptsAsync() {
        int calls = 0;

        Task<bool> restore = sut.RestoreAsync(
            "a",
            _ => {
                calls++;
                return Task.FromResult(false);
            },
            () => true
        );
        await time.AdvanceUntilCompletedAsync(restore);
        bool result = await restore;

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(calls, Is.EqualTo(WebViewRouteRestorer.MaxAttempts));
            Assert.That(navigations, Is.Empty);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task RestoreAsync_DispatchNeverCompletes_ReturnsFalseWithinDeadlineAsync() {
        TaskCompletionSource<bool> never = new();

        Task<bool> restore = sut.RestoreAsync("a", _ => never.Task, () => true);
        await time.AdvanceUntilCompletedAsync(restore);
        bool result = await restore;

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(time.GetUtcNow() - startTime, Is.LessThanOrEqualTo(WebViewRouteRestorer.RestoreDeadline));
            Assert.That(navigations, Is.Empty);
        }
    }

    [Test]
    public async Task RestoreAsync_TimedOutDispatchRunsLater_NavigatesAtMostOnceAsync() {
        List<Action<IServiceProvider>> lateWork = [];
        int calls = 0;

        Task<bool> restore = sut.RestoreAsync(
            "a",
            work => {
                calls++;
                if (calls == 1) {
                    lateWork.Add(work);
                    return new TaskCompletionSource<bool>().Task;
                }

                work(EmptyProvider);
                return Task.FromResult(true);
            },
            () => true
        );
        await time.AdvanceUntilCompletedAsync(restore);
        bool result = await restore;
        lateWork[0](EmptyProvider);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(navigations, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task RestoreAsync_TimedOutDispatchNavigationFailsLater_DoesNotTreatItAsRestoredAndRetriesAsync() {
        int navigateCalls = 0;
        sut = new WebViewRouteRestorer(
            time,
            logger,
            (_, route) => {
                if (Interlocked.Increment(ref navigateCalls) == 1) {
                    throw new InvalidOperationException("navigate");
                }

                navigations.Add(route);
            }
        );
        List<Action<IServiceProvider>> lateWork = [];
        int dispatchCalls = 0;

        Task<bool> restore = sut.RestoreAsync(
            "a",
            work => {
                dispatchCalls++;
                if (dispatchCalls == 1) {
                    lateWork.Add(work);
                    return new TaskCompletionSource<bool>().Task;
                }

                if (dispatchCalls == 2) {
                    // 第一次派送逾時之後才在 renderer 執行，導覽擲出例外。
                    Assert.Throws<InvalidOperationException>(() => lateWork[0](EmptyProvider));
                    return Task.FromResult(false);
                }

                work(EmptyProvider);
                return Task.FromResult(true);
            },
            () => true
        );
        await time.AdvanceUntilCompletedAsync(restore);
        bool result = await restore;

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(dispatchCalls, Is.EqualTo(3));
            Assert.That(navigations, Is.EqualTo(new[] { "a" }));
        }
    }

    [Test]
    public async Task RestoreAsync_TimedOutDispatchRunsAfterRestoreFinished_DoesNotNavigateAsync() {
        List<Action<IServiceProvider>> lateWork = [];

        Task<bool> restore = sut.RestoreAsync(
            "a",
            work => {
                lateWork.Add(work);
                return Task.FromResult(false);
            },
            () => true
        );
        await time.AdvanceUntilCompletedAsync(restore);
        await restore;

        foreach (Action<IServiceProvider> work in lateWork) {
            work(EmptyProvider);
        }

        Assert.That(navigations, Is.Empty);
    }

    [Test]
    public async Task RestoreAsync_TargetInvalid_DoesNotNavigateAndReturnsFalseAsync() {
        bool result = await sut.RestoreAsync(
            "a",
            work => {
                work(EmptyProvider);
                return Task.FromResult(true);
            },
            () => false
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(navigations, Is.Empty);
        }
    }

    [Test]
    public async Task RestoreAsync_DispatchThrows_ReturnsFalseAndLogsWarningAsync() {
        bool result = await sut.RestoreAsync(
            "a",
            _ => throw new InvalidOperationException("boom"),
            () => true
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task RestoreAsync_EmptyRoute_ThrowsArgumentExceptionAsync() {
        await Assert.ThrowsAsync<ArgumentException>(() => sut.RestoreAsync("", _ => Task.FromResult(true), () => true));
    }

    private sealed class EmptyServiceProvider : IServiceProvider {
        public object? GetService(Type serviceType) {
            return null;
        }
    }
}
