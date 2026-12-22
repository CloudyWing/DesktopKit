using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyCoordinatorAcceptingMonitorTests {
    [Test]
    public void AcceptingChanged_RepeatedAndEscalatedCalls_RaisedOnlyOnTransition() {
        BusyCoordinator coordinator = new();
        List<bool> observed = [];
        coordinator.AcceptingChanged += (_, _) => observed.Add(coordinator.IsAccepting);

        coordinator.ResumeAccepting();
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });
        coordinator.StopAccepting();
        coordinator.ResumeAccepting();
        coordinator.ResumeAccepting();

        Assert.That(observed, Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public async Task BusyChanged_StopAndResumeWhileBusy_NotRaisedAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease lease = await coordinator.BeginOperationAsync();
        int raised = 0;
        coordinator.BusyChanged += (_, _) => raised++;

        coordinator.StopAccepting();
        coordinator.ResumeAccepting();
        int observed = raised;
        await lease.DisposeAsync();

        Assert.That(observed, Is.Zero);
    }

    [Test]
    public void AcceptingChanged_HandlerThrows_OtherHandlerStillCalledAndWarningLogged() {
        ListLogger<BusyCoordinator> logger = new();
        BusyCoordinator coordinator = new(logger);
        int called = 0;
        coordinator.AcceptingChanged += (_, _) => throw new InvalidOperationException("boom");
        coordinator.AcceptingChanged += (_, _) => called++;

        coordinator.StopAccepting();

        using (Assert.EnterMultipleScope()) {
            Assert.That(called, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 2304), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task StopAccepting_CancellationCallbackThrows_StillRaisesAcceptingChangedAsync() {
        BusyCoordinator coordinator = new();
        IOperationLease lease = await coordinator.BeginOperationAsync();
        using CancellationTokenRegistration registration = lease.CancellationToken.Register(() => throw new InvalidOperationException("boom"));
        int raised = 0;
        coordinator.AcceptingChanged += (_, _) => raised++;

        Assert.Throws<AggregateException>(() => coordinator.StopAccepting());
        await lease.DisposeAsync();

        Assert.That(raised, Is.EqualTo(1));
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_Default_ResolvesAcceptingMonitorAsSameInstance() {
        ServiceCollection services = new();
        services.AddDesktopKitBusyCoordinator();
        using ServiceProvider provider = services.BuildServiceProvider();

        IAcceptingMonitor monitor = provider.GetRequiredService<IAcceptingMonitor>();

        Assert.That(monitor, Is.SameAs(provider.GetRequiredService<IBusyCoordinator>()));
    }

    [Test]
    public void AddDesktopKitBusyCoordinator_AppRegisteredOwnCoordinator_DoesNotRegisterAcceptingMonitor() {
        ServiceCollection services = new();
        services.AddSingleton<IBusyCoordinator>(new BusyCoordinator());
        services.AddDesktopKitBusyCoordinator();

        Assert.That(services.Any(descriptor => descriptor.ServiceType == typeof(IAcceptingMonitor)), Is.False);
    }
}
