using System.IO;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class WebViewOptionsComposerTests {
    private static readonly string RedirectPath = Path.Combine(Path.GetTempPath(), "dk-redirect");
    private static readonly string MarkerPath = Path.Combine(Path.GetTempPath(), "dk-marker.json");

    [Test]
    public void Compose_Defaults_SetsHostPageRootAndBusyCoordinator() {
        DesktopApp app = CreateApp(options => options.HostPage = @"wwwroot\custom.html");
        IBusyCoordinator coordinator = app.Services.GetRequiredService<IBusyCoordinator>();

        Wpf.WebViewHostOptions result = WebViewOptionsComposer.Compose(app, TestSupportEnvironment.Disabled);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.HostPage, Is.EqualTo(@"wwwroot\custom.html"));
            Assert.That(result.RootComponentType, Is.EqualTo(typeof(TestRootComponent)));
            Assert.That(result.Recovery.BusyCoordinator, Is.SameAs(coordinator));
        }
    }

    [Test]
    public void Compose_Redirected_SetsUserDataFolderUnderRedirect() {
        DesktopApp app = CreateApp();

        Wpf.WebViewHostOptions result = WebViewOptionsComposer.Compose(app, HostTestHelpers.Environment(userDataDirectory: RedirectPath));

        Assert.That(result.UserDataFolder, Is.EqualTo(Path.Combine(Path.GetFullPath(RedirectPath), "webview2")));
    }

    [Test]
    public void Compose_RedirectedAndAppSetUserDataFolder_KeepsApps() {
        DesktopApp app = CreateApp(options => options.MainWindow.ConfigureWebView = (webView, _) => webView.UserDataFolder = @"C:\AppFolder");

        Wpf.WebViewHostOptions result = WebViewOptionsComposer.Compose(app, HostTestHelpers.Environment(userDataDirectory: RedirectPath));

        Assert.That(result.UserDataFolder, Is.EqualTo(@"C:\AppFolder"));
    }

    [Test]
    public void Compose_NotRedirected_LeavesUserDataFolderNull() {
        DesktopApp app = CreateApp();

        Wpf.WebViewHostOptions result = WebViewOptionsComposer.Compose(app, TestSupportEnvironment.Disabled);

        Assert.That(result.UserDataFolder, Is.Null);
    }

    [Test]
    public void Compose_PackagedAndNoUserDataFolder_UsesDataDirectoryWebView2Folder() {
        DesktopApp app = CreateApp(identity: PackagedIdentity());

        Wpf.WebViewHostOptions result = WebViewOptionsComposer.Compose(app, TestSupportEnvironment.Disabled);

        string expected = Path.Combine(app.Services.GetRequiredService<UserDataDirectory>().FullPath, "webview2");
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.UserDataFolder, Is.EqualTo(expected));
            Assert.That(expected, Does.Contain(Path.Combine("LocalCache", "Local")));
        }
    }

    [Test]
    public void Compose_PackagedAndAppSetUserDataFolder_KeepsApps() {
        DesktopApp app = CreateApp(
            options => options.MainWindow.ConfigureWebView = (webView, _) => webView.UserDataFolder = @"C:\AppFolder",
            PackagedIdentity()
        );

        Wpf.WebViewHostOptions result = WebViewOptionsComposer.Compose(app, TestSupportEnvironment.Disabled);

        Assert.That(result.UserDataFolder, Is.EqualTo(@"C:\AppFolder"));
    }

    [Test]
    public void Compose_PackagedAndRedirected_UsesRedirectFolder() {
        DesktopApp app = CreateApp(identity: PackagedIdentity());

        Wpf.WebViewHostOptions result = WebViewOptionsComposer.Compose(app, HostTestHelpers.Environment(userDataDirectory: RedirectPath));

        Assert.That(result.UserDataFolder, Is.EqualTo(Path.Combine(Path.GetFullPath(RedirectPath), "webview2")));
    }

    [Test]
    public void Compose_MarkerEnabled_WrapsRootAfterAppConfigure() {
        DesktopApp app = CreateApp(options => options.MainWindow.ConfigureWebView = (webView, _) => webView.RootComponentType = typeof(OtherRoot));

        Wpf.WebViewHostOptions result = WebViewOptionsComposer.Compose(app, HostTestHelpers.Environment(markerPath: MarkerPath));

        Assert.That(result.RootComponentType, Is.EqualTo(typeof(StartupMarkerRoot<OtherRoot>)));
    }

    [Test]
    public void Compose_MarkerDisabled_DoesNotWrapRoot() {
        DesktopApp app = CreateApp();

        Wpf.WebViewHostOptions result = WebViewOptionsComposer.Compose(app, TestSupportEnvironment.Disabled);

        Assert.That(result.RootComponentType, Is.EqualTo(typeof(TestRootComponent)));
    }

    private static IPackageIdentity PackagedIdentity() {
        IPackageIdentity identity = Substitute.For<IPackageIdentity>();
        identity.HasIdentity.Returns(true);
        identity.LocalApplicationDataPath.Returns(Path.Combine(Path.GetTempPath(), "dk-pkg", "LocalCache", "Local"));
        return identity;
    }

    private static DesktopApp CreateApp(Action<DesktopAppOptions>? configure = null, IPackageIdentity? identity = null) {
        DesktopAppOptions options = new() {
            AppId = "Test.Host",
            RootComponentType = typeof(TestRootComponent)
        };
        options.ConfigureHost = (builder, _) => builder.Services.AddDesktopKitBusyCoordinator();
        configure?.Invoke(options);
        FakeDesktopAppRuntime runtime = new();
        if (identity is not null) {
            runtime.PackageIdentity = identity;
        }

        DesktopApp app = new(options, runtime);
        app.Host = DesktopAppHostFactory.Build(app, TestSupportEnvironment.Disabled);
        return app;
    }

    private sealed class OtherRoot : Microsoft.AspNetCore.Components.ComponentBase {
    }
}
