using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyCoordinatorKeyMonitorRegistrationTests {
    [Test]
    public void AddDesktopKitBusyCoordinator_Default_ResolvesKeyMonitorAsSameInstanceAsCoordinator() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        using ServiceProvider provider = services.BuildServiceProvider();

        IOperationKeyMonitor monitor = provider.GetRequiredService<IOperationKeyMonitor>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(monitor, Is.SameAs(provider.GetRequiredService<IBusyCoordinator>()));
            Assert.That(monitor, Is.SameAs(provider.GetRequiredService<BusyCoordinator>()));
        }
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_CalledTwice_RegistersKeyMonitorOnce() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        services.AddDesktopKitBusyCoordinator();

        Assert.That(services.Count(descriptor => descriptor.ServiceType == typeof(IOperationKeyMonitor)), Is.EqualTo(1));
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_AppRegisteredOwnCoordinator_DoesNotRegisterKeyMonitor() {
        ServiceCollection services = new();
        services.AddSingleton<IBusyCoordinator>(new BusyCoordinator());
        services.AddDesktopKitBusyCoordinator();

        Assert.That(services.Any(descriptor => descriptor.ServiceType == typeof(IOperationKeyMonitor)), Is.False);
    }
}
