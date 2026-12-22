using CloudyWing.DesktopKit.Updates;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

public sealed partial class UpdateServiceTests {
    [Test]
    public async Task CheckAsync_NoUpdate_EntersCheckingThenUpToDate() {
        UpdateService service = CreateService();
        List<UpdatePhase> phases = RecordPhases(service);

        UpdateState result = await service.CheckAsync();

        Assert.That(phases, Is.EqualTo(new[] { UpdatePhase.Checking, UpdatePhase.UpToDate }));
        Assert.That(result.Phase, Is.EqualTo(UpdatePhase.UpToDate));
    }

    [Test]
    public async Task CheckAsync_NewVersion_GoesThroughAvailableDownloadingReady() {
        GivenOffer("1.2.3");
        UpdateService service = CreateService();
        List<UpdatePhase> phases = RecordPhases(service);

        UpdateState result = await service.CheckAsync();

        Assert.That(phases, Is.EqualTo(new[] {
            UpdatePhase.Checking,
            UpdatePhase.Available,
            UpdatePhase.Downloading,
            UpdatePhase.Ready
        }));
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
            Assert.That(result.AvailableVersion, Is.EqualTo("1.2.3"));
            Assert.That(result.CurrentVersion, Is.EqualTo("1.0.0"));
        }
    }

    [Test]
    public async Task CheckAsync_EngineThrows_SetsFailedWithFixedReason() {
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("secret detail 503"));
        UpdateService service = CreateService();

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Check));
            Assert.That(result.FailureReason, Is.EqualTo("無法連線到更新來源，請稍後再試。"));
            Assert.That(result.FailureReason, Does.Not.Contain("503"));
        }
    }

    [Test]
    public async Task CheckAsync_EngineThrowsWhileReady_RestoresReady() {
        UpdateService service = await CreateReadyServiceAsync();
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
            Assert.That(result.AvailableVersion, Is.EqualTo("1.2.3"));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.None));
        }
    }

    [Test]
    public async Task CheckAsync_SourceChangedWhileReadyAndNoUpdate_SetsUpToDateAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        SwitchSource();
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(null));

        UpdateState result = await service.CheckAsync();
        UpdateApplyResult apply = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.UpToDate));
            Assert.That(result.AvailableVersion, Is.Null);
            Assert.That(apply.Status, Is.EqualTo(UpdateApplyStatus.NotReady));
        }
    }

    [Test]
    public async Task CheckAsync_SourceChangedWhileReadyAndSameVersion_DownloadsFromNewSourceAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        SwitchSource();
        List<UpdatePhase> phases = RecordPhases(service);

        UpdateState result = await service.CheckAsync();
        UpdateApplyResult apply = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(phases.Take(4), Is.EqualTo(new[] {
                UpdatePhase.Checking,
                UpdatePhase.Available,
                UpdatePhase.Downloading,
                UpdatePhase.Ready
            }));
            Assert.That(result.AvailableVersion, Is.EqualTo("1.2.3"));
            Assert.That(apply.Status, Is.EqualTo(UpdateApplyStatus.Started));
        }
        await engine.ReceivedWithAnyArgs(2).DownloadAsync(default!, default!, default);
    }

    [Test]
    public async Task CheckAsync_SourceChangedWhileReadyInManualModeAndSameVersion_StaysAvailableAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        await service.SetDownloadModeAsync(UpdateDownloadMode.Manual);
        SwitchSource();

        UpdateState result = await service.CheckAsync();

        Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Available));
        await engine.ReceivedWithAnyArgs(1).DownloadAsync(default!, default!, default);
    }

    [Test]
    public async Task CheckAsync_SourceChangedWhileReadyAndEngineThrows_SetsFailedAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        SwitchSource();
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));

        UpdateState result = await service.CheckAsync();
        UpdateApplyResult apply = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Check));
            Assert.That(apply.Status, Is.EqualTo(UpdateApplyStatus.NotReady));
        }
    }

    [Test]
    public async Task CheckAsync_SourceChangedWhileReadyAndCancelled_ReturnsToIdleAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        SwitchSource();
        using CancellationTokenSource cancellation = new();
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>()).Returns(_ => {
            cancellation.Cancel();
            return Task.FromException<UpdateOffer?>(new OperationCanceledException());
        });

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await service.CheckAsync(cancellation.Token)
        );

        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
    }

    [Test]
    public async Task CheckAsync_SourceChangedWhileReadyAndDownloadFails_SetsFailedAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        SwitchSource();
        GivenOffer("1.3.0");
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("offline"));

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Download));
        }
    }

    [Test]
    public async Task CheckAsync_SourceChangedWhileReadyAndDownloadCancelledByCaller_ReturnsToIdleAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        SwitchSource();
        using CancellationTokenSource cancellation = new();
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(_ => {
                cancellation.Cancel();
                return Task.FromException(new OperationCanceledException());
            });

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await service.CheckAsync(cancellation.Token)
        );

        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
    }

    [Test]
    public async Task CheckAsync_SourceChangedWhileReadyAndDownloadCancelledByUser_StaysAvailableAsync() {
        UpdateService service = await CreateReadyServiceAsync();
        SwitchSource();
        GivenOffer("1.3.0");
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(_ => {
                service.CancelDownload();
                return Task.FromException(new OperationCanceledException());
            });

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Available));
            Assert.That(result.AvailableVersion, Is.EqualTo("1.3.0"));
        }
    }

    private void SwitchSource() {
        feedProvider.GetCustomFeedUrl().Returns("https://other.example.com/feed");
    }

    [Test]
    public async Task CheckAsync_OfferWithBlankVersion_SetsFailed() {
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(new UpdateOffer { Version = " " }));
        UpdateService service = CreateService();

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Check));
        }
    }

    [TestCase("http://example.com/feed")]
    [TestCase("ftp://example.com/feed")]
    [TestCase("https://user:pass@example.com/feed")]
    public async Task CheckAsync_InvalidCustomFeed_SetsFailedAndDoesNotCallEngine(string feedUrl) {
        feedProvider.GetCustomFeedUrl().Returns(feedUrl);
        UpdateService service = CreateService();

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Check));
            Assert.That(result.FailureReason, Is.EqualTo("更新來源必須是 HTTPS 網址，且不可包含帳號密碼。"));
        }
        await engine.DidNotReceiveWithAnyArgs().CheckAsync(default!, default);
    }

    [Test]
    public async Task CheckAsync_NotInstalled_SetsNotInstalledAndDoesNotCallEngine() {
        engine.IsInstalled.Returns(false);
        UpdateService service = CreateService();

        UpdateState result = await service.CheckAsync();

        Assert.That(result.Phase, Is.EqualTo(UpdatePhase.NotInstalled));
        await engine.DidNotReceiveWithAnyArgs().CheckAsync(default!, default);
    }

    [Test]
    public async Task CheckAsync_AutoCheckDisabled_ManualCheckStillRuns() {
        preferenceStore.LoadAutoCheckEnabled().Returns(false);
        UpdateService service = CreateService();

        UpdateState result = await service.CheckAsync();

        Assert.That(service.IsAutoCheckEnabled, Is.False);
        Assert.That(result.Phase, Is.EqualTo(UpdatePhase.UpToDate));
        await engine.Received(1).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task CheckAsync_CustomFeed_PassesCustomFeedSelectionToEngine() {
        feedProvider.GetCustomFeedUrl().Returns("https://updates.example.com/feed");
        UpdateService service = CreateService();

        await service.CheckAsync();

        await engine.Received(1).CheckAsync(
            Arg.Is<UpdateSourceSelection>(selection => selection.Kind == UpdateSourceKind.CustomFeed
                && selection.Location.AbsoluteUri == "https://updates.example.com/feed"),
            Arg.Any<CancellationToken>()
        );
    }

    [Test]
    public async Task CheckAsync_CheckInProgress_ReturnsCurrentStateWithoutSecondCall() {
        TaskCompletionSource<UpdateOffer?> pending = new();
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>()).Returns(pending.Task);
        UpdateService service = CreateService();
        Task<UpdateState> first = service.CheckAsync();

        UpdateState second = await service.CheckAsync();
        pending.SetResult(null);
        await first;

        Assert.That(second.Phase, Is.EqualTo(UpdatePhase.Checking));
        await engine.Received(1).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SetAutoCheckEnabledAsync_Disabled_SavesPreferenceAndUpdatesProperty() {
        UpdateService service = CreateService();

        await service.SetAutoCheckEnabledAsync(false);

        Assert.That(service.IsAutoCheckEnabled, Is.False);
        await preferenceStore.Received(1).SaveAutoCheckEnabledAsync(false, Arg.Any<CancellationToken>());
    }
}
