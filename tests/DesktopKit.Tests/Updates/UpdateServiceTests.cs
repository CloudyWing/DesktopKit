using CloudyWing.DesktopKit.Updates;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

[TestFixture]
public sealed partial class UpdateServiceTests {
    private const string RepositoryUrl = "https://github.com/example/app";

    private IUpdateEngine engine = null!;
    private IUpdateFeedProvider feedProvider = null!;
    private IUpdatePreferenceStore preferenceStore = null!;
    private IUpdateApplyGate gate = null!;
    private FakeTimeProvider timeProvider = null!;
    private DesktopKitUpdateOptions options = null!;
    private List<IUpdateApplyHook> hooks = null!;
    private List<UpdateService> services = null!;

    [SetUp]
    public void SetUp() {
        engine = Substitute.For<IUpdateEngine>();
        engine.IsInstalled.Returns(true);
        engine.CurrentVersion.Returns("1.0.0");
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(null));
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        feedProvider = Substitute.For<IUpdateFeedProvider>();
        feedProvider.GetCustomFeedUrl().Returns((string?)null);

        preferenceStore = Substitute.For<IUpdatePreferenceStore>();
        preferenceStore.LoadAutoCheckEnabled().Returns(true);
        preferenceStore.SaveAutoCheckEnabledAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        gate = Substitute.For<IUpdateApplyGate>();
        gate.GetAvailability().Returns(new UpdateApplyAvailability { CanApply = true });
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(UpdateApplyGateResult.Granted()));

        timeProvider = new FakeTimeProvider();
        options = new DesktopKitUpdateOptions();
        hooks = [];
        services = [];
    }

    [TearDown]
    public void TearDown() {
        foreach (UpdateService service in services) {
            service.Dispose();
        }
    }

    private UpdateService CreateService(ILogger<UpdateService>? logger = null) {
        UpdateService service = new(
            engine,
            feedProvider,
            preferenceStore,
            gate,
            hooks,
            new UpdateConfiguration(RepositoryUrl, options),
            timeProvider,
            logger
        );
        services.Add(service);
        return service;
    }

    private void GivenOffer(string version) {
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(new UpdateOffer { Version = version }));
    }

    private async Task<UpdateService> CreateReadyServiceAsync(string version = "1.2.3") {
        GivenOffer(version);
        UpdateService service = CreateService();
        await service.CheckAsync();
        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        return service;
    }

    private static List<UpdatePhase> RecordPhases(UpdateService service) {
        List<UpdatePhase> phases = [];
        service.StateChanged += (_, _) => phases.Add(service.State.Phase);
        return phases;
    }
}
