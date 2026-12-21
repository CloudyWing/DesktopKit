using CloudyWing.DesktopKit.Updates;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

public sealed partial class UpdateServiceTests {
    [Test]
    public async Task Start_CalledTwice_ChecksOnlyOnce() {
        UpdateService service = CreateService();
        List<UpdatePhase> phases = RecordPhases(service);

        service.Start();
        service.Start();
        await service.BackgroundCheckTask;

        Assert.That(phases, Does.Contain(UpdatePhase.Checking));
        await engine.Received(1).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Start_AutoCheckDisabled_DoesNotCallEngine() {
        preferenceStore.LoadAutoCheckEnabled().Returns(false);
        UpdateService service = CreateService();

        service.Start();
        await service.BackgroundCheckTask;

        await engine.DidNotReceiveWithAnyArgs().CheckAsync(default!, default);
    }

    [Test]
    public async Task Start_PeriodicCheckEnabled_ChecksAfterInterval() {
        options.IsPeriodicCheckEnabled = true;
        UpdateService service = CreateService();
        service.Start();
        await service.BackgroundCheckTask;

        timeProvider.Advance(TimeSpan.FromHours(24));
        await service.BackgroundCheckTask;

        await engine.Received(2).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Start_PeriodicCheckDisabled_DoesNotCheckAfterInterval() {
        UpdateService service = CreateService();
        service.Start();
        await service.BackgroundCheckTask;

        timeProvider.Advance(TimeSpan.FromHours(48));
        await service.BackgroundCheckTask;

        await engine.Received(1).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Start_PeriodicTickWithAutoCheckDisabled_DoesNotCallEngine() {
        options.IsPeriodicCheckEnabled = true;
        UpdateService service = CreateService();
        service.Start();
        await service.BackgroundCheckTask;
        await service.SetAutoCheckEnabledAsync(false);

        timeProvider.Advance(TimeSpan.FromHours(24));
        await service.BackgroundCheckTask;

        await engine.Received(1).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Start_NotInstalled_DoesNotCallEngine() {
        engine.IsInstalled.Returns(false);
        UpdateService service = CreateService();

        service.Start();
        await service.BackgroundCheckTask;

        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.NotInstalled));
        await engine.DidNotReceiveWithAnyArgs().CheckAsync(default!, default);
    }
}
