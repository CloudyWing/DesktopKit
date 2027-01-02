using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Updates;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

[TestFixture]
public sealed class UpdateApplyGateServiceCollectionExtensionsTests {
    private const string RepositoryUrl = "https://github.com/example/app";

    [Test]
    public void AddDesktopKitBusyUpdateApplyGate_BeforeAddDesktopKitUpdates_ResolvesBusyGate() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        services.AddDesktopKitBusyUpdateApplyGate();
        services.AddDesktopKitUpdates(RepositoryUrl);
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IUpdateApplyGate>(), Is.InstanceOf<BusyCoordinatorUpdateApplyGate>());
    }

    [Test]
    public void AddDesktopKitBusyUpdateApplyGate_AfterAddDesktopKitUpdates_ResolvesBusyGate() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        services.AddDesktopKitUpdates(RepositoryUrl);
        services.AddDesktopKitBusyUpdateApplyGate();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IUpdateApplyGate>(), Is.InstanceOf<BusyCoordinatorUpdateApplyGate>());
    }

    [Test]
    public async Task AddDesktopKitBusyUpdateApplyGate_TemplateRegistrationOrder_GateFollowsRegisteredOperationsAsync() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        services.AddDesktopKitUpdates(RepositoryUrl);
        services.AddDesktopKitBusyUpdateApplyGate();
        using ServiceProvider provider = services.BuildServiceProvider();
        IBusyCoordinator coordinator = provider.GetRequiredService<IBusyCoordinator>();
        IUpdateApplyGate gate = provider.GetRequiredService<IUpdateApplyGate>();

        bool canApplyWithoutOperations = gate.GetAvailability().CanApply;
        IOperationLease lease = await coordinator.BeginOperationAsync();
        bool canApplyWhileBusy = gate.GetAvailability().CanApply;
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(gate, Is.InstanceOf<BusyCoordinatorUpdateApplyGate>());
            Assert.That(canApplyWithoutOperations, Is.True);
            Assert.That(canApplyWhileBusy, Is.False);
            Assert.That(gate.GetAvailability().CanApply, Is.True);
        }
    }

    [Test]
    public async Task AddDesktopKitBusyUpdateApplyGate_Configure_AppliesReasonsAsync() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        services.AddDesktopKitBusyUpdateApplyGate(options => {
            options.BusyReason = "忙碌中";
            options.ClosingReason = "關閉中";
        });
        using ServiceProvider provider = services.BuildServiceProvider();
        IBusyCoordinator coordinator = provider.GetRequiredService<IBusyCoordinator>();
        IUpdateApplyGate gate = provider.GetRequiredService<IUpdateApplyGate>();

        IOperationLease lease = await coordinator.BeginOperationAsync();
        UpdateApplyAvailability busy = gate.GetAvailability();
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });
        UpdateApplyAvailability closing = gate.GetAvailability();
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(busy.Reason, Is.EqualTo("忙碌中"));
            Assert.That(closing.Reason, Is.EqualTo("關閉中"));
        }
    }

    [Test]
    public async Task AddDesktopKitBusyUpdateApplyGate_ResolvedGate_UsesSameCoordinatorInstanceAsync() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        services.AddDesktopKitBusyUpdateApplyGate();
        using ServiceProvider provider = services.BuildServiceProvider();
        IBusyCoordinator coordinator = provider.GetRequiredService<IBusyCoordinator>();
        IUpdateApplyGate gate = provider.GetRequiredService<IUpdateApplyGate>();

        IOperationLease lease = await coordinator.BeginOperationAsync();
        bool canApplyWhileBusy = gate.GetAvailability().CanApply;
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(canApplyWhileBusy, Is.False);
            Assert.That(gate.GetAvailability().CanApply, Is.True);
        }
    }

    [Test]
    public void AddDesktopKitBusyUpdateApplyGate_AppRegisteredOwnGate_KeepsAppGate() {
        ServiceCollection services = new();
        FakeGate appGate = new();
        services.AddSingleton<IUpdateApplyGate>(appGate);
        services.AddDesktopKitBusyCoordinator();
        services.AddDesktopKitUpdates(RepositoryUrl);
        services.AddDesktopKitBusyUpdateApplyGate();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.That(provider.GetRequiredService<IUpdateApplyGate>(), Is.SameAs(appGate));
    }

    [Test]
    public void AddDesktopKitBusyUpdateApplyGate_NoCoordinatorRegistered_ResolvingGateThrowsInvalidOperationException() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyUpdateApplyGate();
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IUpdateApplyGate>());
    }

    [Test]
    public void AddDesktopKitBusyUpdateApplyGate_NullServices_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => UpdateApplyGateServiceCollectionExtensions.AddDesktopKitBusyUpdateApplyGate(null!));
    }

    private sealed class FakeGate : IUpdateApplyGate {
        public event EventHandler? AvailabilityChanged {
            add { }
            remove { }
        }

        public UpdateApplyAvailability GetAvailability() {
            return new UpdateApplyAvailability { CanApply = true };
        }

        public ValueTask<UpdateApplyGateResult> EnterAsync(CancellationToken cancellationToken) {
            return ValueTask.FromResult(UpdateApplyGateResult.Granted());
        }
    }
}
