using CloudyWing.DesktopKit.Updates;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

public sealed partial class UpdateServiceTests {
    private const string OtherFeedUrl = "https://updates.example.com/feed";

    [Test]
    public async Task Check_AvailableSourceChangedAndCheckCancelled_DoesNotRestoreOldOfferAsync() {
        UpdateService service = await CreateManualAvailableServiceAsync();
        using CancellationTokenSource cancellation = new();
        feedProvider.GetCustomFeedUrl().Returns(OtherFeedUrl);
        GivenCheckCancelled(cancellation);

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.CheckAsync(cancellation.Token));

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
            Assert.That(service.State.AvailableVersion, Is.Null);
        }
    }

    [Test]
    public async Task Check_AvailableSourceChangedAndDownloadCancelled_DoesNotRestoreOldOfferAsync() {
        UpdateService service = await CreateManualAvailableServiceAsync();
        using CancellationTokenSource cancellation = new();
        feedProvider.GetCustomFeedUrl().Returns(OtherFeedUrl);
        GivenDownloadedOfferWithCancelledDownload("2.0.0", cancellation);

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.CheckAsync(cancellation.Token));

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
            Assert.That(service.State.AvailableVersion, Is.Null);
        }
    }

    [Test]
    public async Task Check_AvailableSameSourceAndCheckCancelled_RestoresOfferAsync() {
        UpdateService service = await CreateManualAvailableServiceAsync();
        using CancellationTokenSource cancellation = new();
        GivenCheckCancelled(cancellation);

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.CheckAsync(cancellation.Token));

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Available));
            Assert.That(service.State.AvailableVersion, Is.EqualTo("1.2.3"));
        }

        UpdateState downloaded = await service.DownloadAsync();
        Assert.That(downloaded.Phase, Is.EqualTo(UpdatePhase.Ready));
    }

    [Test]
    public async Task Check_AvailableSameSourceAndDownloadCancelled_RestoresOfferAsync() {
        UpdateService service = await CreateManualAvailableServiceAsync();
        using CancellationTokenSource cancellation = new();
        GivenDownloadedOfferWithCancelledDownload("1.2.3", cancellation);

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.CheckAsync(cancellation.Token));

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Available));
            Assert.That(service.State.AvailableVersion, Is.EqualTo("1.2.3"));
        }
    }

    [Test]
    public async Task Check_NewerVersionDownloadCancelled_ShowsVersionThatDownloadWillGetAsync() {
        UpdateService service = await CreateManualAvailableServiceAsync();
        using CancellationTokenSource cancellation = new();
        GivenDownloadedOfferWithCancelledDownload("1.2.4", cancellation);

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.CheckAsync(cancellation.Token));

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Available));
            Assert.That(service.State.AvailableVersion, Is.EqualTo("1.2.4"));
        }

        engine.ClearReceivedCalls();
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        await service.DownloadAsync();
        await engine.Received(1).DownloadAsync(
            Arg.Is<UpdateOffer>(offer => offer.Version == "1.2.4"),
            Arg.Any<IProgress<int>>(),
            Arg.Any<CancellationToken>()
        );
    }

    [Test]
    public async Task Check_DownloadFailedThenSourceChangedAndCheckCancelled_DoesNotRestoreOldVersionAsync() {
        UpdateService service = await CreateManualAvailableServiceAsync();
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("disk")));
        await service.DownloadAsync();
        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Failed));
        using CancellationTokenSource cancellation = new();
        feedProvider.GetCustomFeedUrl().Returns(OtherFeedUrl);
        GivenCheckCancelled(cancellation);

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.CheckAsync(cancellation.Token));

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
            Assert.That(service.State.AvailableVersion, Is.Null);
        }
    }

    private async Task<UpdateService> CreateManualAvailableServiceAsync() {
        GivenOffer("1.2.3");
        preferenceStore.LoadDownloadMode().Returns(UpdateDownloadMode.Manual);
        UpdateService service = CreateService();
        await service.CheckAsync();
        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Available));
        return service;
    }

    private void GivenCheckCancelled(CancellationTokenSource cancellation) {
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(_ => {
                cancellation.Cancel();
                return Task.FromException<UpdateOffer?>(new OperationCanceledException(cancellation.Token));
            });
    }

    // 手動模式只有套件已在本機的新版會在檢查中直接下載，因此以它走到檢查內的下載取消路徑。
    private void GivenDownloadedOfferWithCancelledDownload(string version, CancellationTokenSource cancellation) {
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(new UpdateOffer { Version = version, IsDownloaded = true }));
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(_ => {
                cancellation.Cancel();
                return Task.FromException(new OperationCanceledException(cancellation.Token));
            });
    }
}
