using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Wpf.Tests.Support;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewRouteNavigationTests {
    private static readonly IServiceProvider FirstProvider = new MarkerServiceProvider("first");
    private static readonly IServiceProvider SecondProvider = new MarkerServiceProvider("second");

    private SignalingTimeProvider time = null!;
    private List<(string Marker, string Route)> navigations = null!;
    private WebViewRouteRestorer sut = null!;

    [SetUp]
    public void SetUp() {
        time = new SignalingTimeProvider();
        navigations = [];
        sut = new WebViewRouteRestorer(
            time,
            new ListLogger<WebViewRouteNavigationTests>(),
            (provider, route) => navigations.Add((((MarkerServiceProvider)provider).Marker, route))
        );
    }

    [TestCase("claude")]
    [TestCase("/claude")]
    [TestCase("claude?tab=1")]
    [TestCase("/a/b#x")]
    [TestCase("/")]
    [TestCase("items/12:30")]
    [TestCase("/a:b")]
    public void NormalizeForNavigation_ValidRoutes_ReturnsRouteUnchanged(string route) {
        Assert.That(WebViewRoute.NormalizeForNavigation(route), Is.EqualTo(route));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("https://example.com/a")]
    [TestCase("//example.com/a")]
    [TestCase(@"\\server\share")]
    [TestCase("javascript:alert(1)")]
    [TestCase("mailto:a@b.c")]
    [TestCase(@"C:\Windows")]
    [TestCase("a:b")]
    [TestCase("  //example.com/a")]
    [TestCase("\t//example.com/a")]
    [TestCase(@" \\server\share")]
    [TestCase(@" \evil")]
    [TestCase(@"/\example.com/a")]
    [TestCase(@"\/example.com/a")]
    [TestCase(@" /\example.com/a")]
    [TestCase(" javascript:alert(1)")]
    [TestCase(@"\\")]
    [TestCase("a\u0001b")]
    [TestCase("a\nb")]
    public void NormalizeForNavigation_InvalidRoutes_ThrowsArgumentException(string? route) {
        Assert.Throws<ArgumentException>(() => WebViewRoute.NormalizeForNavigation(route));
    }

    [Test]
    public void NormalizeForNavigation_SurroundingWhitespace_ReturnsTrimmedRoute() {
        Assert.That(WebViewRoute.NormalizeForNavigation("  /claude?tab=1 \n"), Is.EqualTo("/claude?tab=1"));
    }

    [Test]
    public async Task RestoreAsync_NavigationDispatchFalseThenTrue_RetriesUntilDispatchedAndNavigatesOnceAsync() {
        int calls = 0;

        Task<bool> restore = sut.RestoreAsync(
            "claude",
            work => {
                if (++calls <= 2) {
                    return Task.FromResult(false);
                }

                work(FirstProvider);
                return Task.FromResult(true);
            },
            () => true
        );
        await time.AdvanceUntilCompletedAsync(restore);

        using (Assert.EnterMultipleScope()) {
            Assert.That(await restore, Is.True);
            Assert.That(calls, Is.EqualTo(3));
            Assert.That(navigations, Is.EqualTo(new[] { ("first", "claude") }));
        }
    }

    [Test]
    public async Task RestoreAsync_DispatchTargetChangesBetweenAttempts_NavigatesOnCurrentTargetAsync() {
        IServiceProvider? current = null;
        int attempts = 0;

        Task<bool> restore = sut.RestoreAsync(
            "claude",
            work => {
                attempts++;
                if (current is null) {
                    // 第一次嘗試時目標尚未就緒，之後目標被新控制項取代。
                    current = SecondProvider;
                    return Task.FromResult(false);
                }

                work(current);
                return Task.FromResult(true);
            },
            () => true
        );
        await time.AdvanceUntilCompletedAsync(restore);

        using (Assert.EnterMultipleScope()) {
            Assert.That(await restore, Is.True);
            Assert.That(attempts, Is.EqualTo(2));
            Assert.That(navigations, Is.EqualTo(new[] { ("second", "claude") }));
        }
    }

    [Test]
    public async Task RestoreAsync_NavigationNeverDispatched_ReturnsFalseAfterDeadlineAsync() {
        Task<bool> restore = sut.RestoreAsync("claude", _ => Task.FromResult(false), () => true);
        await time.AdvanceUntilCompletedAsync(restore);

        using (Assert.EnterMultipleScope()) {
            Assert.That(await restore, Is.False);
            Assert.That(navigations, Is.Empty);
        }
    }

    private sealed class MarkerServiceProvider : IServiceProvider {
        public MarkerServiceProvider(string marker) {
            Marker = marker;
        }

        public string Marker { get; }

        public object? GetService(Type serviceType) {
            return null;
        }
    }
}
