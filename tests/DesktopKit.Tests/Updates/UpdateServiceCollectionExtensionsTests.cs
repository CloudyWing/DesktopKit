using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Updates;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

[TestFixture]
public sealed class UpdateServiceCollectionExtensionsTests {
    private const string RepositoryUrl = "https://github.com/example/app";

    [Test]
    public void AddDesktopKitUpdates_DefaultRegistration_ResolvesSingletonService() {
        ServiceCollection services = new();
        services.AddDesktopKitUpdates(RepositoryUrl);
        using ServiceProvider provider = services.BuildServiceProvider();

        IUpdateService first = provider.GetRequiredService<IUpdateService>();
        IUpdateService second = provider.GetRequiredService<IUpdateService>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.SameAs(second));
            Assert.That(first.State.Phase, Is.EqualTo(UpdatePhase.NotInstalled));
            Assert.That(first.IsAutoCheckEnabled, Is.True);
        }
    }

    [Test]
    public void AddDesktopKitUpdates_DefaultRegistration_ResolvesVelopackEngine() {
        ServiceCollection services = new();
        services.AddDesktopKitUpdates(RepositoryUrl);
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IUpdateEngine>(), Is.InstanceOf<VelopackUpdateEngine>());
    }

    [Test]
    public void AddDesktopKitUpdates_AppRegisteredGate_TakesPrecedenceOverDefault() {
        IUpdateApplyGate gate = Substitute.For<IUpdateApplyGate>();
        ServiceCollection services = new();
        services.AddSingleton(gate);
        services.AddDesktopKitUpdates(RepositoryUrl);
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IUpdateApplyGate>(), Is.SameAs(gate));
    }

    [Test]
    public void AddDesktopKitUpdates_Options_AreAppliedAndRegistered() {
        ServiceCollection services = new();
        services.AddDesktopKitUpdates(RepositoryUrl, options => options.ApplyUpdateOnExit = true);
        using ServiceProvider provider = services.BuildServiceProvider();

        DesktopKitUpdateOptions options = provider.GetRequiredService<DesktopKitUpdateOptions>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(options.ApplyUpdateOnExit, Is.True);
            Assert.That(options.IsPeriodicCheckEnabled, Is.False);
            Assert.That(options.PeriodicCheckInterval, Is.EqualTo(TimeSpan.FromHours(24)));
            Assert.That(options.ApplyGateTimeout, Is.EqualTo(TimeSpan.FromSeconds(30)));
        }
    }

    [TestCase("http://github.com/example/app")]
    [TestCase("https://user:pass@github.com/example/app")]
    [TestCase("not a url")]
    [TestCase("")]
    public void AddDesktopKitUpdates_InvalidRepositoryUrl_ThrowsArgumentException(string url) {
        ServiceCollection services = new();

        Assert.Throws<ArgumentException>(() => services.AddDesktopKitUpdates(url));
    }

    [Test]
    public void AddDesktopKitUpdates_NonPositiveInterval_ThrowsArgumentException() {
        ServiceCollection services = new();

        Assert.Throws<ArgumentException>(() => services.AddDesktopKitUpdates(RepositoryUrl, options => options.PeriodicCheckInterval = TimeSpan.Zero));
        Assert.Throws<ArgumentException>(() => services.AddDesktopKitUpdates(RepositoryUrl, options => options.ApplyGateTimeout = TimeSpan.FromSeconds(-1)));
    }

    [Test]
    public void AddDesktopKitUpdates_IntervalAndTimeoutAboveTimerLimits_ThrowArgumentException() {
        ServiceCollection services = new();

        Assert.Throws<ArgumentException>(() => services.AddDesktopKitUpdates(RepositoryUrl, options => options.PeriodicCheckInterval = TimeSpan.FromDays(50)));
        Assert.Throws<ArgumentException>(() => services.AddDesktopKitUpdates(RepositoryUrl, options => options.ApplyGateTimeout = TimeSpan.FromDays(25)));
    }

    [Test]
    public void AddDesktopKitUpdates_UndefinedDefaultDownloadMode_ThrowsArgumentException() {
        ServiceCollection services = new();

        Assert.Throws<ArgumentException>(
            () => services.AddDesktopKitUpdates(RepositoryUrl, options => options.DefaultDownloadMode = (UpdateDownloadMode)99)
        );
    }

    [Test]
    public void AddDesktopKitUpdates_IntervalAndTimeoutAtLimits_AreAccepted() {
        ServiceCollection services = new();

        Assert.DoesNotThrow(() => services.AddDesktopKitUpdates(RepositoryUrl, options => {
            options.PeriodicCheckInterval = TimeSpan.FromDays(49);
            options.ApplyGateTimeout = TimeSpan.FromDays(24);
        }));
    }

    [Test]
    public void AddDesktopKitUpdates_IntervalAndTimeoutExactlyAtTimerLimits_AreAccepted() {
        ServiceCollection services = new();

        Assert.DoesNotThrow(() => services.AddDesktopKitUpdates(RepositoryUrl, options => {
            options.PeriodicCheckInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1d);
            options.ApplyGateTimeout = TimeSpan.FromMilliseconds(int.MaxValue);
        }));
    }

    [Test]
    public void AddDesktopKitUpdates_IntervalOneMillisecondAboveTimerLimit_ThrowsArgumentException() {
        ServiceCollection services = new();

        Assert.Throws<ArgumentException>(() => services.AddDesktopKitUpdates(
            RepositoryUrl,
            options => options.PeriodicCheckInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1d) + TimeSpan.FromMilliseconds(1)
        ));
    }

    [Test]
    public void AddDesktopKitUpdates_TimeoutOneMillisecondAboveCancellationLimit_ThrowsArgumentException() {
        ServiceCollection services = new();

        Assert.Throws<ArgumentException>(() => services.AddDesktopKitUpdates(
            RepositoryUrl,
            options => options.ApplyGateTimeout = TimeSpan.FromMilliseconds(int.MaxValue) + TimeSpan.FromMilliseconds(1)
        ));
    }

    [Test]
    public void AddDesktopKitMudBlazor_DefaultRegistration_ResolvesThemeServiceWithSystemMode() {
        ServiceCollection services = new();
        services.AddDesktopKitMudBlazor();
        using ServiceProvider provider = services.BuildServiceProvider();

        ThemeService service = provider.GetRequiredService<ThemeService>();

        Assert.That(service.Mode, Is.EqualTo(ThemeMode.System));
        Assert.That(provider.GetRequiredService<ThemeService>(), Is.SameAs(service));
    }

    [Test]
    public void AddDesktopKitMudBlazor_AppRegisteredStore_TakesPrecedenceOverDefault() {
        IThemePreferenceStore store = Substitute.For<IThemePreferenceStore>();
        store.Load().Returns(ThemeMode.Dark);
        ServiceCollection services = new();
        services.AddSingleton(store);
        services.AddDesktopKitMudBlazor();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<ThemeService>().Mode, Is.EqualTo(ThemeMode.Dark));
    }
}
