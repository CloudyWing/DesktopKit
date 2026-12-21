using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
public sealed class WpfServiceCollectionExtensionsTests {
    [Test]
    public void AddDesktopKitWpf_Default_AddsServiceDescriptors() {
        ServiceCollection services = new();

        services.AddDesktopKitWpf();

        Assert.That(services, Is.Not.Empty);
    }

    [Test]
    public void AddDesktopKitWpf_DeveloperToolsEnabled_AddsExactlyOneMoreDescriptor() {
        ServiceCollection withoutTools = new();
        ServiceCollection withTools = new();

        withoutTools.AddDesktopKitWpf(options => options.AreDevToolsEnabled = false);
        withTools.AddDesktopKitWpf(options => options.AreDevToolsEnabled = true);

        Assert.That(withTools, Has.Count.EqualTo(withoutTools.Count + 1));
    }

    [Test]
    public void AddDesktopKitWpf_Default_ReturnsSameServiceCollection() {
        ServiceCollection services = new();

        IServiceCollection result = services.AddDesktopKitWpf();

        Assert.That(result, Is.SameAs(services));
    }

    [Test]
    public void AddDesktopKitWpf_NullServices_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => WpfServiceCollectionExtensions.AddDesktopKitWpf(null!));
    }
}
