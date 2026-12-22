using CloudyWing.DesktopKit.Updates;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

/// <summary>
/// 驗證更新來源改變後，服務在關閉時與重新啟動套用的行為。
/// </summary>
[TestFixture]
public sealed class UpdateServiceOriginTests {
    private const string RepositoryUrl = "https://github.com/example/app";
    private const string FeedA = "https://a.example/";
    private const string FeedB = "https://b.example/";

    private VelopackTestHost host = null!;
    private IUpdateFeedProvider feedProvider = null!;
    private IUpdateApplyGate gate = null!;
    private List<IUpdateApplyHook> hooks = null!;
    private List<UpdateService> services = null!;

    [SetUp]
    public void SetUp() {
        host = new VelopackTestHost();
        host.A.Publish("2.0.0");
        feedProvider = Substitute.For<IUpdateFeedProvider>();
        feedProvider.GetCustomFeedUrl().Returns(FeedA);
        gate = Substitute.For<IUpdateApplyGate>();
        gate.GetAvailability().Returns(new UpdateApplyAvailability { CanApply = true });
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(UpdateApplyGateResult.Granted()));
        hooks = [];
        services = [];
    }

    [TearDown]
    public void TearDown() {
        foreach (UpdateService service in services) {
            service.Dispose();
        }

        host.Dispose();
    }

    [Test]
    public async Task ApplyOnExitAsync_PendingFromCurrentSource_AppliesConfirmedPackageAsync() {
        await DownloadInEarlierRunAsync();
        UpdateService service = CreateService(host.CreateEngine());

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Started));
        Assert.That(host.Launches.Single(), Does.Contain("--package").And.Contain(host.PackagePath("2.0.0")));
    }

    [Test]
    public async Task ApplyOnExitAsync_PendingFromOtherSource_SkipsAsync() {
        await DownloadInEarlierRunAsync();
        feedProvider.GetCustomFeedUrl().Returns(FeedB);
        UpdateService service = CreateService(host.CreateEngine());

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
        Assert.That(host.Launches, Is.Empty);
    }

    [Test]
    public async Task ApplyOnExitAsync_PendingWithoutOrigin_SkipsAsync() {
        host.PlacePackage("2.0.0", "A");
        UpdateService service = CreateService(host.CreateEngine());

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
        Assert.That(host.Launches, Is.Empty);
    }

    [Test]
    public async Task ApplyOnExitAsync_NoOfferAndInvalidSource_SkipsAsync() {
        await DownloadInEarlierRunAsync();
        feedProvider.GetCustomFeedUrl().Returns("http://insecure.example/");
        UpdateService service = CreateService(host.CreateEngine());

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
        Assert.That(host.Launches, Is.Empty);
    }

    [TestCase(FeedB)]
    [TestCase("http://insecure.example/")]
    public async Task ApplyOnExitAsync_ReadyAndSourceChanged_ReturnsSourceChangedAsync(string current) {
        UpdateService service = await CreateReadyServiceAsync();
        feedProvider.GetCustomFeedUrl().Returns(current);

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.SourceChanged));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
            Assert.That(host.Launches, Is.Empty);
        }
    }

    [Test]
    public async Task ApplyOnExitAsync_FeedProviderThrows_ReturnsFailedAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        feedProvider.GetCustomFeedUrl().Throws(new InvalidOperationException("broken"));

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Failed));
            Assert.That(result.Reason, Is.EqualTo(UpdateMessages.FeedProviderFailed));
            Assert.That(host.Launches, Is.Empty);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ApplyOnExitAsync_SourceChangesDuringHook_ReturnsSourceChangedAsync(bool hasReadyOffer) {
        UpdateService first = await CreateReadyServiceAsync();
        IUpdateApplyHook hook = Substitute.For<IUpdateApplyHook>();
        hook.BeforeApplyAsync(Arg.Any<CancellationToken>()).Returns(_ => {
            feedProvider.GetCustomFeedUrl().Returns(FeedB);
            return ValueTask.FromResult(UpdateHookResult.Success);
        });
        hooks.Add(hook);
        UpdateService service = hasReadyOffer ? await CreateReadyServiceAsync() : CreateService(host.CreateEngine());

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.SourceChanged));
            Assert.That(host.Launches, Is.Empty);
        }
    }

    [Test]
    public async Task ApplyAndRestartAsync_PackageMissing_ReturnsFailedAndStaysReadyAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        File.Delete(host.PackagePath("2.0.0"));

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Failed));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
            Assert.That(host.Launches, Is.Empty);
        }
    }

    [Test]
    public async Task CheckAsync_ReadyPackageMissing_DownloadsAgainAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        File.Delete(host.PackagePath("2.0.0"));

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
            Assert.That(host.MarkerOf("2.0.0"), Is.EqualTo("A"));
            Assert.That(host.A.Downloads, Has.Count.EqualTo(2));
        }
    }

    [Test]
    public async Task CheckAsync_ReadyPackageMissingAndNoNewVersion_DropsReadyAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        File.Delete(host.PackagePath("2.0.0"));
        host.A.Clear();

        UpdateState result = await service.CheckAsync();
        UpdateApplyResult applied = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.UpToDate));
            Assert.That(applied.Status, Is.EqualTo(UpdateApplyStatus.NotReady));
        }
    }

    [Test]
    public async Task CheckAsync_ReadyPackageMissingAndCheckFails_DropsReadyAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        File.Delete(host.PackagePath("2.0.0"));
        host.A.FeedRequested = () => throw new HttpRequestException("offline");

        UpdateState result = await service.CheckAsync();

        Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
    }

    [Test]
    public async Task CheckAsync_ReadyPackageMissingAndCheckCancelled_DropsReadyAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        File.Delete(host.PackagePath("2.0.0"));
        using CancellationTokenSource cancellation = new();
        host.A.FeedRequested = () => {
            cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
        };

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.CheckAsync(cancellation.Token));

        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
    }

    [Test]
    public async Task CheckAsync_ReadyPackageMissingAndRedownloadCancelled_DropsReadyAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        File.Delete(host.PackagePath("2.0.0"));
        using CancellationTokenSource cancellation = new();
        host.A.Downloaded = () => {
            cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
        };

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.CheckAsync(cancellation.Token));

        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
    }

    [Test]
    public async Task CheckAsync_NewerVersionDownloadCancelled_DropsReadyRemovedByCleanupAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        host.A.Publish("3.0.0");
        using CancellationTokenSource cancellation = new();
        host.A.Downloaded = () => {
            cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
        };

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.CheckAsync(cancellation.Token));

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.Exists(host.PackagePath("2.0.0")), Is.False);
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
        }
    }

    [Test]
    public async Task CheckAsync_ReadyPackageValidAndCheckFails_StaysReadyAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        host.A.FeedRequested = () => throw new HttpRequestException("offline");

        UpdateState result = await service.CheckAsync();

        Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
    }

    private async Task DownloadInEarlierRunAsync() {
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer? offer = await engine.CheckAsync(VelopackTestHost.Selection("a"), CancellationToken.None);
        await engine.DownloadAsync(offer!, Substitute.For<IProgress<int>>(), CancellationToken.None);
    }

    private async Task<UpdateService> CreateReadyServiceAsync() {
        UpdateService service = CreateService(host.CreateEngine());
        await service.CheckAsync();
        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        return service;
    }

    private UpdateService CreateService(IUpdateEngine engine) {
        UpdateService service = new(
            engine,
            feedProvider,
            Substitute.For<IUpdatePreferenceStore>(),
            gate,
            hooks,
            new UpdateConfiguration(RepositoryUrl, new DesktopKitUpdateOptions { ApplyUpdateOnExit = true }),
            TimeProvider.System
        );
        services.Add(service);
        return service;
    }
}
