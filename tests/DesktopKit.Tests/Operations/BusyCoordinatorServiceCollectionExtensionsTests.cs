using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyCoordinatorServiceCollectionExtensionsTests {
    [Test]
    public void AddDesktopKitBusyCoordinator_Registered_ResolvesSameSingletonInstanceForBothTypes() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        using ServiceProvider provider = services.BuildServiceProvider();

        IBusyCoordinator asInterface = provider.GetRequiredService<IBusyCoordinator>();
        BusyCoordinator asConcrete = provider.GetRequiredService<BusyCoordinator>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(asInterface, Is.SameAs(asConcrete));
            Assert.That(provider.GetRequiredService<IBusyCoordinator>(), Is.SameAs(asInterface));
        }
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_Registered_ResolvesOperationTrackerAsSameInstance() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        using ServiceProvider provider = services.BuildServiceProvider();

        IOperationTracker tracker = provider.GetRequiredService<IOperationTracker>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(tracker, Is.SameAs(provider.GetRequiredService<IBusyCoordinator>()));
            Assert.That(tracker, Is.SameAs(provider.GetRequiredService<BusyCoordinator>()));
        }
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_AppRegisteredOwnCoordinator_DoesNotRegisterOperationTracker() {
        ServiceCollection services = new();
        services.AddSingleton<IBusyCoordinator>(new BusyCoordinator());
        services.AddDesktopKitBusyCoordinator();

        Assert.That(services.Any(descriptor => descriptor.ServiceType == typeof(IOperationTracker)), Is.False);
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_AppRegisteredOwnCoordinator_IsNotOverridden() {
        ServiceCollection services = new();
        BusyCoordinator custom = new();
        services.AddSingleton<IBusyCoordinator>(custom);
        services.AddDesktopKitBusyCoordinator();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IBusyCoordinator>(), Is.SameAs(custom));
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_NullServices_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => CoreServiceCollectionExtensions.AddDesktopKitBusyCoordinator(null!));
    }

    [Test]
    public async Task AddDesktopKitBusyCoordinator_LoggerInContainer_LogsHandlerExceptionsAsync() {
        ServiceCollection services = new();
        ListLogger<BusyCoordinator> logger = new();
        services.AddSingleton<ILogger<BusyCoordinator>>(logger);
        services.AddDesktopKitBusyCoordinator();
        using ServiceProvider provider = services.BuildServiceProvider();
        IBusyCoordinator coordinator = provider.GetRequiredService<IBusyCoordinator>();
        coordinator.BusyChanged += (_, _) => throw new InvalidOperationException("handler failure");

        IOperationLease lease = await coordinator.BeginOperationAsync();

        Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        await lease.DisposeAsync();
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_ResolvingWithoutLogger_Works() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.DoesNotThrow(() => provider.GetRequiredService<IBusyCoordinator>());
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_Called_ReturnsSameServiceCollection() {
        ServiceCollection services = new();

        IServiceCollection result = services.AddDesktopKitBusyCoordinator();

        Assert.That(result, Is.SameAs(services));
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_AppRegisteredOwnCoordinator_DoesNotRegisterConcreteType() {
        ServiceCollection services = new();
        services.AddSingleton<IBusyCoordinator>(new BusyCoordinator());

        services.AddDesktopKitBusyCoordinator();

        using ServiceProvider provider = services.BuildServiceProvider();
        using (Assert.EnterMultipleScope()) {
            Assert.That(services.Any(descriptor => descriptor.ServiceType == typeof(BusyCoordinator)), Is.False);
            Assert.That(provider.GetService<BusyCoordinator>(), Is.Null);
        }
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_CalledTwice_RegistersOnceAndKeepsSameInstance() {
        ServiceCollection services = new();

        services.AddDesktopKitBusyCoordinator();
        services.AddDesktopKitBusyCoordinator();

        using ServiceProvider provider = services.BuildServiceProvider();
        using (Assert.EnterMultipleScope()) {
            Assert.That(services.Count(descriptor => descriptor.ServiceType == typeof(IBusyCoordinator)), Is.EqualTo(1));
            Assert.That(provider.GetRequiredService<IBusyCoordinator>(), Is.SameAs(provider.GetRequiredService<BusyCoordinator>()));
        }
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_OnlyKeyedCoordinatorRegistered_StillRegistersDefaultCoordinator() {
        ServiceCollection services = new();
        BusyCoordinator keyed = new();
        services.AddKeyedSingleton<IBusyCoordinator>("custom", keyed);

        services.AddDesktopKitBusyCoordinator();

        using ServiceProvider provider = services.BuildServiceProvider();
        IBusyCoordinator resolved = provider.GetRequiredService<IBusyCoordinator>();
        using (Assert.EnterMultipleScope()) {
            Assert.That(resolved, Is.SameAs(provider.GetRequiredService<BusyCoordinator>()));
            Assert.That(resolved, Is.Not.SameAs(keyed));
            Assert.That(provider.GetRequiredKeyedService<IBusyCoordinator>("custom"), Is.SameAs(keyed));
        }
    }
}
