using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Updates;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

[TestFixture]
public sealed class UpdateServicePackagedTests {
    private const string RepositoryUrl = "https://github.com/example/app";

    private IUpdateEngine engine = null!;
    private IPackageIdentity identity = null!;
    private FakeTimeProvider timeProvider = null!;
    private List<UpdateService> services = null!;

    [SetUp]
    public void SetUp() {
        engine = Substitute.For<IUpdateEngine>();
        engine.IsInstalled.Returns(true);
        engine.CurrentVersion.Returns("1.0.0");
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(null));

        identity = Substitute.For<IPackageIdentity>();
        identity.HasIdentity.Returns(true);
        timeProvider = new FakeTimeProvider();
        services = [];
    }

    [TearDown]
    public void TearDown() {
        foreach (UpdateService service in services) {
            service.Dispose();
        }
    }

    [Test]
    public void Constructor_HasIdentity_InitialPhaseIsManagedByStore() {
        UpdateService sut = CreateService(identity);

        Assert.That(sut.State.Phase, Is.EqualTo(UpdatePhase.ManagedByStore));
    }

    [Test]
    public async Task Start_HasIdentity_DoesNotCheckEngineAsync() {
        UpdateService sut = CreateService(identity);

        sut.Start();
        await sut.BackgroundCheckTask;
        timeProvider.Advance(TimeSpan.FromDays(2));

        using (Assert.EnterMultipleScope()) {
            await engine.DidNotReceive().CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
            Assert.That(sut.State.Phase, Is.EqualTo(UpdatePhase.ManagedByStore));
        }
    }

    [Test]
    public async Task CheckAsync_HasIdentity_DoesNotCallEngineAndKeepsManagedByStoreAsync() {
        UpdateService sut = CreateService(identity);

        UpdateState state = await sut.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(state.Phase, Is.EqualTo(UpdatePhase.ManagedByStore));
            await engine.DidNotReceive().CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task ApplyAndRestartAsync_HasIdentity_ReturnsNotReadyWithoutCallingEngineAsync() {
        UpdateService sut = CreateService(identity);

        UpdateApplyResult result = await sut.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.NotReady));
            engine.DidNotReceive().ApplyAndRestart(Arg.Any<UpdateOffer>());
        }
    }

    [Test]
    public async Task ApplyOnExitAsync_HasIdentity_ReturnsSkippedWithoutCallingEngineAsync() {
        UpdateService sut = CreateService(identity);

        UpdateApplyResult result = await sut.ApplyOnExitAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
            engine.DidNotReceive().ApplyOnExit(Arg.Any<UpdateOffer?>());
        }
    }

    [Test]
    public async Task CheckAsync_IdentityRemovedAfterManagedByStore_ReturnsToEngineResultAsync() {
        UpdateService sut = CreateService(identity);
        await sut.CheckAsync();

        identity.HasIdentity.Returns(false);
        UpdateState state = await sut.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(state.Phase, Is.EqualTo(UpdatePhase.UpToDate));
            await engine.Received(1).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task CheckAsync_NoIdentity_UsesEngineAsync() {
        UpdateService sut = CreateService(null);

        UpdateState state = await sut.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(state.Phase, Is.EqualTo(UpdatePhase.UpToDate));
            await engine.Received(1).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
        }
    }

    private UpdateService CreateService(IPackageIdentity? packageIdentity) {
        IUpdateFeedProvider feedProvider = Substitute.For<IUpdateFeedProvider>();
        feedProvider.GetCustomFeedUrl().Returns((string?)null);
        IUpdatePreferenceStore preferenceStore = Substitute.For<IUpdatePreferenceStore>();
        preferenceStore.LoadAutoCheckEnabled().Returns(true);
        IUpdateApplyGate gate = Substitute.For<IUpdateApplyGate>();
        gate.GetAvailability().Returns(new UpdateApplyAvailability { CanApply = true });

        UpdateService service = new(
            engine,
            feedProvider,
            preferenceStore,
            gate,
            [],
            new UpdateConfiguration(RepositoryUrl, new DesktopKitUpdateOptions()),
            timeProvider,
            null,
            packageIdentity
        );
        services.Add(service);
        return service;
    }
}
