using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

public sealed partial class UpdateServiceTests {
    private const string Notes = "- 修正問題\n- 新增功能";

    [Test]
    public async Task Check_ManualModeAndOffer_StopsAtAvailableWithoutDownloadAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        UpdateService service = CreateService();

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Available));
            Assert.That(result.AvailableVersion, Is.EqualTo("1.2.3"));
            Assert.That(service.GetApplyAvailability().CanApply, Is.False);
        }

        await engine.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default!, default);
    }

    [Test]
    public async Task Check_ManualModeAndOfferAlreadyDownloaded_GoesToReadyAsync() {
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(new UpdateOffer { Version = "1.2.3", IsDownloaded = true }));
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        UpdateService service = CreateService();
        List<string> readyVersions = [];
        service.UpdateReady += (_, e) => readyVersions.Add(e.Version);

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
            Assert.That(result.AvailableVersion, Is.EqualTo("1.2.3"));
            Assert.That(readyVersions, Is.EqualTo(new[] { "1.2.3" }));
        }

        await engine.Received(1).DownloadAsync(
            Arg.Is<UpdateOffer>(offer => offer.Version == "1.2.3"),
            Arg.Any<IProgress<int>>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Test]
    public async Task Check_AutomaticModeAndOffer_DoesNotStopAtAvailableAsync() {
        GivenOffer("1.2.3");
        UpdateService service = CreateService();
        List<UpdatePhase> phases = RecordPhases(service);

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.DownloadMode, Is.EqualTo(UpdateDownloadMode.Automatic));
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
            Assert.That(phases, Is.EqualTo(new[] { UpdatePhase.Checking, UpdatePhase.Available, UpdatePhase.Downloading, UpdatePhase.Ready }));
        }
    }

    [Test]
    public async Task BackgroundCheck_ManualModeAndOffer_StopsAtAvailableAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        UpdateService service = CreateService();

        service.Start();
        await service.BackgroundCheckTask;

        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Available));
        await engine.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default!, default);
    }

    [Test]
    public async Task DownloadAsync_Available_DownloadsToReadyAndRaisesUpdateReadyAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        UpdateService service = CreateService();
        List<string> versions = [];
        service.UpdateReady += (_, e) => versions.Add(e.Version);
        await service.CheckAsync();

        UpdateState result = await service.DownloadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
            Assert.That(result.DownloadPercent, Is.EqualTo(100));
            Assert.That(versions, Is.EqualTo(new[] { "1.2.3" }));
            Assert.That(service.GetApplyAvailability().CanApply, Is.True);
        }
    }

    [Test]
    public async Task DownloadAsync_ManualDownloadThrows_SetsFailedWithDownloadKindAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new IOException("disk full"));
        UpdateService service = CreateService();
        await service.CheckAsync();

        UpdateState result = await service.DownloadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Download));
        }
    }

    [Test]
    public async Task DownloadAsync_NotAvailable_ReturnsStateWithoutDownloadingAsync() {
        UpdateService service = CreateService();

        UpdateState result = await service.DownloadAsync();

        Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Idle));
        await engine.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default!, default);
    }

    [Test]
    public async Task CancelDownload_ManualDownloading_ReturnsToAvailableKeepingVersionAndNotesAsync() {
        GivenOfferWithNotes("1.2.3", Notes);
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        TaskCompletionSource started = GivenBlockingDownload();
        UpdateService service = CreateService();
        await service.CheckAsync();
        Task<UpdateState> download = service.DownloadAsync();
        await started.Task;

        bool cancelled = service.CancelDownload();
        UpdateState result = await download;

        using (Assert.EnterMultipleScope()) {
            Assert.That(cancelled, Is.True);
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Available));
            Assert.That(result.AvailableVersion, Is.EqualTo("1.2.3"));
            Assert.That(result.ReleaseNotes, Is.EqualTo(Notes));
        }
    }

    [Test]
    public async Task CancelDownload_AutoDownloading_ReturnsToAvailableAsync() {
        GivenOfferWithNotes("1.2.3", Notes);
        TaskCompletionSource started = GivenBlockingDownload();
        UpdateService service = CreateService();
        Task<UpdateState> check = service.CheckAsync();
        await started.Task;

        bool cancelled = service.CancelDownload();
        UpdateState result = await check;

        using (Assert.EnterMultipleScope()) {
            Assert.That(cancelled, Is.True);
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Available));
            Assert.That(result.AvailableVersion, Is.EqualTo("1.2.3"));
        }
    }

    [Test]
    public async Task CancelDownload_ThenDownloadAsync_DownloadsAgainAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        TaskCompletionSource started = GivenBlockingDownload();
        UpdateService service = CreateService();
        await service.CheckAsync();
        Task<UpdateState> first = service.DownloadAsync();
        await started.Task;
        service.CancelDownload();
        await first;
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        UpdateState second = await service.DownloadAsync();

        Assert.That(second.Phase, Is.EqualTo(UpdatePhase.Ready));
    }

    [Test]
    public async Task CancelDownload_NoDownload_ReturnsFalseWithoutStateChangeAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        UpdateService service = CreateService();
        await service.CheckAsync();
        int changes = 0;
        service.StateChanged += (_, _) => changes++;

        bool cancelled = service.CancelDownload();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cancelled, Is.False);
            Assert.That(changes, Is.Zero);
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Available));
        }
    }

    [Test]
    public async Task DownloadAsync_CallerCancelled_RestoresAvailableAndThrowsAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        TaskCompletionSource started = GivenBlockingDownload();
        UpdateService service = CreateService();
        await service.CheckAsync();
        using CancellationTokenSource caller = new();
        Task<UpdateState> download = service.DownloadAsync(caller.Token);
        await started.Task;

        await caller.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await download);
        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Available));
    }

    [Test]
    public async Task DismissAvailableUpdate_Available_GoesToUpToDateAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        UpdateService service = CreateService();
        await service.CheckAsync();

        bool dismissed = service.DismissAvailableUpdate();
        UpdateState afterDownload = await service.DownloadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(dismissed, Is.True);
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.UpToDate));
            Assert.That(service.State.AvailableVersion, Is.Null);
            Assert.That(afterDownload.Phase, Is.EqualTo(UpdatePhase.UpToDate));
        }
    }

    [Test]
    public void DismissAvailableUpdate_NotAvailable_DoesNothing() {
        UpdateService service = CreateService();
        int changes = 0;
        service.StateChanged += (_, _) => changes++;

        bool dismissed = service.DismissAvailableUpdate();

        using (Assert.EnterMultipleScope()) {
            Assert.That(dismissed, Is.False);
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
            Assert.That(changes, Is.Zero);
        }
    }

    [Test]
    public async Task DismissAvailableUpdate_DownloadInProgress_ReturnsFalseAndKeepsDownloadingAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        TaskCompletionSource started = GivenBlockingDownload();
        UpdateService service = CreateService();
        await service.CheckAsync();
        Task<UpdateState> download = service.DownloadAsync();
        await started.Task;

        bool dismissed = service.DismissAvailableUpdate();
        service.CancelDownload();
        await download;

        using (Assert.EnterMultipleScope()) {
            Assert.That(dismissed, Is.False);
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Available));
        }
    }

    [Test]
    public async Task SetDownloadModeAsync_Manual_SavesToStoreAndUpdatesPropertyAsync() {
        preferenceStore.SaveDownloadModeAsync(Arg.Any<UpdateDownloadMode>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        UpdateService service = CreateService();
        int changes = 0;
        service.StateChanged += (_, _) => changes++;

        await service.SetDownloadModeAsync(UpdateDownloadMode.Manual);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.DownloadMode, Is.EqualTo(UpdateDownloadMode.Manual));
            Assert.That(changes, Is.EqualTo(1));
        }

        await preferenceStore.Received(1).SaveDownloadModeAsync(UpdateDownloadMode.Manual, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task SetDownloadModeAsync_SaveThrows_KeepsModeAndLogsWarningAsync() {
        preferenceStore.SaveDownloadModeAsync(Arg.Any<UpdateDownloadMode>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new IOException("locked"));
        ListLogger<UpdateService> logger = new();
        UpdateService service = CreateService(logger);

        await service.SetDownloadModeAsync(UpdateDownloadMode.Manual);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.DownloadMode, Is.EqualTo(UpdateDownloadMode.Manual));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task SetDownloadModeAsync_UndefinedMode_ThrowsArgumentOutOfRangeExceptionAsync() {
        UpdateService service = CreateService();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await service.SetDownloadModeAsync((UpdateDownloadMode)99));
    }

    [Test]
    public async Task SetDownloadModeAsync_WhileDownloading_DoesNotCancelDownloadAsync() {
        GivenOffer("1.2.3");
        TaskCompletionSource started = GivenBlockingDownload();
        UpdateService service = CreateService();
        Task<UpdateState> check = service.CheckAsync();
        await started.Task;

        await service.SetDownloadModeAsync(UpdateDownloadMode.Manual);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Downloading));
            Assert.That(check.IsCompleted, Is.False);
        }

        service.CancelDownload();
        await check;
    }

    [Test]
    public void Constructor_StoreReturnsNull_UsesOptionsDefault() {
        options.DefaultDownloadMode = UpdateDownloadMode.Manual;
        preferenceStore.LoadDownloadMode().Returns((UpdateDownloadMode?)null);

        UpdateService service = CreateService();

        Assert.That(service.DownloadMode, Is.EqualTo(UpdateDownloadMode.Manual));
    }

    [Test]
    public void Constructor_StoreReturnsValue_OverridesOptionsDefault() {
        options.DefaultDownloadMode = UpdateDownloadMode.Manual;
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Automatic);

        UpdateService service = CreateService();

        Assert.That(service.DownloadMode, Is.EqualTo(UpdateDownloadMode.Automatic));
    }

    [Test]
    public void Constructor_StoreReturnsUndefinedValue_UsesOptionsDefault() {
        options.DefaultDownloadMode = UpdateDownloadMode.Manual;
        preferenceStore.LoadDownloadMode().Returns((UpdateDownloadMode)99);

        UpdateService service = CreateService();

        Assert.That(service.DownloadMode, Is.EqualTo(UpdateDownloadMode.Manual));
    }

    [Test]
    public void Constructor_StoreThrows_UsesOptionsDefault() {
        options.DefaultDownloadMode = UpdateDownloadMode.Manual;
        preferenceStore.LoadDownloadMode().Throws(new IOException("locked"));
        ListLogger<UpdateService> logger = new();

        UpdateService service = CreateService(logger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.DownloadMode, Is.EqualTo(UpdateDownloadMode.Manual));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task Check_OfferWithReleaseNotes_StateCarriesNotesAsync() {
        GivenOfferWithNotes("1.2.3", Notes);
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        UpdateService service = CreateService();
        List<string?> notes = [];
        service.StateChanged += (_, _) => notes.Add(service.State.ReleaseNotes);

        UpdateState available = await service.CheckAsync();
        await service.DownloadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(available.ReleaseNotes, Is.EqualTo(Notes));
            Assert.That(service.State.ReleaseNotes, Is.EqualTo(Notes));
            Assert.That(notes.Skip(1), Is.All.EqualTo(Notes));
        }
    }

    [Test]
    public async Task Check_OfferWithoutReleaseNotes_StateNotesNullAsync() {
        GivenOffer("1.2.3");
        UpdateService service = CreateService();

        UpdateState result = await service.CheckAsync();

        Assert.That(result.ReleaseNotes, Is.Null);
    }

    [Test]
    public async Task DownloadAsync_SourceChangedAfterCheck_FailsWithoutDownloadingAsync() {
        UpdateService service = await CreateAvailableServiceAsync();
        feedProvider.GetCustomFeedUrl().Returns("https://other.example.com/feed");

        UpdateState result = await service.DownloadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Download));
            Assert.That(result.FailureReason, Is.EqualTo("更新來源已變更，請重新檢查更新。"));
            Assert.That(result.AvailableVersion, Is.Null);
        }

        await engine.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default!, default);
    }

    [Test]
    public async Task DownloadAsync_FeedProviderThrows_FailsWithReasonAndCanRetryAsync() {
        UpdateService service = await CreateAvailableServiceAsync();
        bool providerFails = true;
        feedProvider.GetCustomFeedUrl()
            .Returns(_ => providerFails ? throw new InvalidOperationException("detail") : null);

        UpdateState failed = await service.DownloadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(failed.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(failed.FailureKind, Is.EqualTo(UpdateFailureKind.Download));
            Assert.That(failed.FailureReason, Is.EqualTo("無法取得自訂更新來源，請稍後再試。"));
        }

        await engine.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default!, default);

        providerFails = false;
        await service.CheckAsync();
        UpdateState retried = await service.DownloadAsync();

        Assert.That(retried.Phase, Is.EqualTo(UpdatePhase.Ready));
    }

    [Test]
    public async Task DownloadAsync_SourceBecomesInvalid_FailsWithoutDownloadingAsync() {
        UpdateService service = await CreateAvailableServiceAsync();
        feedProvider.GetCustomFeedUrl().Returns("http://insecure.example.com/feed");

        UpdateState result = await service.DownloadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Download));
            Assert.That(result.FailureReason, Is.EqualTo("更新來源必須是 HTTPS 網址，且不可包含帳號密碼。"));
        }

        await engine.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default!, default);
    }

    [Test]
    public async Task DownloadAsync_SameCustomSource_DownloadsToReadyAsync() {
        feedProvider.GetCustomFeedUrl().Returns("https://feed.example.com/a");
        UpdateService service = await CreateAvailableServiceAsync();

        UpdateState result = await service.DownloadAsync();

        Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
    }

    [Test]
    public async Task DownloadAsync_RecheckedAfterSourceChanged_DownloadsFromNewSourceAsync() {
        UpdateService service = await CreateAvailableServiceAsync();
        feedProvider.GetCustomFeedUrl().Returns("https://other.example.com/feed");
        await service.DownloadAsync();
        GivenOffer("2.0.0");

        await service.CheckAsync();
        UpdateState result = await service.DownloadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
            Assert.That(result.AvailableVersion, Is.EqualTo("2.0.0"));
        }

        await engine.Received(1).CheckAsync(
            Arg.Is<UpdateSourceSelection>(selection => selection.Location == new Uri("https://other.example.com/feed")),
            Arg.Any<CancellationToken>()
        );
        await engine.Received(1).DownloadAsync(
            Arg.Is<UpdateOffer>(offer => offer.Version == "2.0.0"),
            Arg.Any<IProgress<int>>(),
            Arg.Any<CancellationToken>()
        );
    }

    private async Task<UpdateService> CreateAvailableServiceAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        UpdateService service = CreateService();
        await service.CheckAsync();
        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Available));
        return service;
    }

    private void GivenOfferWithNotes(string version, string notes) {
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(new UpdateOffer { Version = version, ReleaseNotes = notes }));
    }

    /// <summary>
    /// 讓下載停在進行中，直到傳入的權杖被取消才以取消結束；回傳的工作在下載開始時完成。
    /// </summary>
    private TaskCompletionSource GivenBlockingDownload() {
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(call => {
                CancellationToken token = call.ArgAt<CancellationToken>(2);
                TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
                token.Register(() => completion.TrySetCanceled(token));
                started.TrySetResult();
                return completion.Task;
            });
        return started;
    }
}
