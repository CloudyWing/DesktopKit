using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Store;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
public sealed class WpfSystemServiceCollectionExtensionsTests {
    [Test]
    public void AddDesktopKitWpfSystemServices_RegistersThreeServicesAsSingletons() {
        ServiceCollection services = new();

        services.AddDesktopKitWpfSystemServices();

        using (Assert.EnterMultipleScope()) {
            AssertSingleton<IFileDialogService, WpfFileDialogService>(services);
            AssertSingleton<IMultiFileDialogService, WpfFileDialogService>(services);
            AssertSingleton<IClipboardService, WpfClipboardService>(services);
            AssertSingleton<IExternalLauncher, ShellExternalLauncher>(services);
            AssertSingleton<IFileLauncher, ShellExternalLauncher>(services);
            Assert.That(services.Any(descriptor => descriptor.ServiceType == typeof(IUserNotificationService)), Is.False);
        }
    }

    [Test]
    public void AddDesktopKitWpfSystemServices_StoreServices_ResolveWithWindowsPackageIdentity() {
        ServiceCollection services = new();

        services.AddDesktopKitWpfSystemServices();
        using ServiceProvider provider = services.BuildServiceProvider();

        using (Assert.EnterMultipleScope()) {
            Assert.That(provider.GetRequiredService<IPackageIdentity>(), Is.SameAs(WindowsPackageIdentity.Current));
            Assert.That(provider.GetRequiredService<IStoreQueryService>(), Is.TypeOf<WindowsStoreQueryService>());
            Assert.That(provider.GetRequiredService<IStoreLicenseService>(), Is.TypeOf<WindowsStoreLicenseService>());
        }
    }

    [Test]
    public void AddDesktopKitStore_EmptyCollection_ResolvesIdentityAndQueryService() {
        ServiceCollection services = new();

        services.AddDesktopKitStore();
        using ServiceProvider provider = services.BuildServiceProvider();

        using (Assert.EnterMultipleScope()) {
            Assert.That(provider.GetRequiredService<IPackageIdentity>(), Is.SameAs(MsixPackageIdentity.Current));
            Assert.That(provider.GetRequiredService<IStoreQueryService>(), Is.TypeOf<WindowsStoreQueryService>());
        }
    }

    [Test]
    public void AddDesktopKitStore_QueryServiceRegisteredFirst_IsNotOverridden() {
        ServiceCollection services = new();
        IStoreQueryService appService = Substitute.For<IStoreQueryService>();
        services.AddSingleton(appService);

        services.AddDesktopKitStore();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IStoreQueryService>(), Is.SameAs(appService));
    }

    [Test]
    public void AddDesktopKitStore_NullServices_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => StoreServiceCollectionExtensions.AddDesktopKitStore(null!));
    }

    [Test]
    public void AddDesktopKitWpfSystemServices_AppRegisteredFirst_IsNotOverridden() {
        ServiceCollection services = new();
        FakeLauncher appLauncher = new();
        services.AddSingleton<IExternalLauncher>(appLauncher);

        services.AddDesktopKitWpfSystemServices();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IExternalLauncher>(), Is.SameAs(appLauncher));
    }

    [Test]
    public async Task AddDesktopKitWpfSystemServices_LauncherOptionsRegisteredBeforehand_AreInjectedIntoLauncherAsync() {
        ServiceCollection services = new();
        services.AddSingleton(new ExternalLauncherOptions { AllowedUrlSchemes = ["https"] });

        services.AddDesktopKitWpfSystemServices();
        using ServiceProvider provider = services.BuildServiceProvider();
        ExternalLaunchStatus status = await provider.GetRequiredService<IExternalLauncher>().OpenUrlAsync("http://example.com");

        Assert.That(status, Is.EqualTo(ExternalLaunchStatus.Rejected));
    }

    [Test]
    public void AddDesktopKitWpfSystemServices_ClipboardOptionsRegisteredBeforehand_AreInjectedIntoClipboardService() {
        ServiceCollection services = new();
        services.AddSingleton(new WpfClipboardOptions { MaxAttempts = 0 });

        services.AddDesktopKitWpfSystemServices();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Throws<ArgumentOutOfRangeException>(() => provider.GetRequiredService<IClipboardService>());
    }

    [Test]
    public void AddDesktopKitWpfSystemServices_NullServices_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => WpfSystemServiceCollectionExtensions.AddDesktopKitWpfSystemServices(null!));
    }

    private static void AssertSingleton<TService, TImplementation>(ServiceCollection services) {
        ServiceDescriptor descriptor = services.Single(item => item.ServiceType == typeof(TService));

        Assert.That(descriptor.ImplementationType, Is.EqualTo(typeof(TImplementation)));
        Assert.That(descriptor.Lifetime, Is.EqualTo(ServiceLifetime.Singleton));
    }

    private sealed class FakeLauncher : IExternalLauncher {
        public Task<ExternalLaunchStatus> OpenUrlAsync(string url, CancellationToken cancellationToken = default) {
            return Task.FromResult(ExternalLaunchStatus.Started);
        }

        public Task<ExternalLaunchStatus> OpenFolderAsync(string path, CancellationToken cancellationToken = default) {
            return Task.FromResult(ExternalLaunchStatus.Started);
        }
    }
}
