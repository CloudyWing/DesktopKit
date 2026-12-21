using CloudyWing.DesktopKit.Updates;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

public sealed partial class UpdateServiceTests {
    [Test]
    public async Task CheckAsync_Download_ReportsPercentInState() {
        GivenOffer("1.2.3");
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(call => {
                IProgress<int> progress = call.ArgAt<IProgress<int>>(1);
                progress.Report(40);
                progress.Report(80);
                return Task.CompletedTask;
            });
        UpdateService service = CreateService();
        List<int> percents = [];
        service.StateChanged += (_, _) => {
            if (service.State.Phase == UpdatePhase.Downloading) {
                percents.Add(service.State.DownloadPercent);
            }
        };

        UpdateState result = await service.CheckAsync();

        Assert.That(percents, Is.EqualTo(new[] { 0, 40, 80 }));
        Assert.That(result.DownloadPercent, Is.EqualTo(100));
    }

    [Test]
    public async Task CheckAsync_DownloadThrows_SetsFailedAndKeepsAvailableVersion() {
        GivenOffer("1.2.3");
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new IOException("disk full"));
        UpdateService service = CreateService();

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.AvailableVersion, Is.EqualTo("1.2.3"));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Download));
            Assert.That(result.FailureReason, Is.EqualTo("請稍後再試。"));
        }
    }

    [Test]
    public async Task CheckAsync_Ready_RaisesUpdateReadyOnceWithVersion() {
        GivenOffer("1.2.3");
        UpdateService service = CreateService();
        List<string> versions = [];
        service.UpdateReady += (_, e) => versions.Add(e.Version);

        await service.CheckAsync();

        Assert.That(versions, Is.EqualTo(new[] { "1.2.3" }));
    }

    [Test]
    public async Task CheckAsync_SameVersionTwice_RaisesUpdateReadyOnce() {
        GivenOffer("1.2.3");
        UpdateService service = CreateService();
        int count = 0;
        service.UpdateReady += (_, _) => count++;

        await service.CheckAsync();
        UpdateState second = await service.CheckAsync();

        Assert.That(count, Is.EqualTo(1));
        Assert.That(second.Phase, Is.EqualTo(UpdatePhase.Ready));
        await engine.Received(1).DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task CheckAsync_ReadyAndNoUpdateReturned_StaysReady() {
        UpdateService service = await CreateReadyServiceAsync();
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(null));

        UpdateState result = await service.CheckAsync();

        Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Ready));
    }

    [Test]
    public async Task CheckAsync_NewerVersionAfterReady_RaisesUpdateReadyAgain() {
        UpdateService service = await CreateReadyServiceAsync("1.2.3");
        List<string> versions = [];
        service.UpdateReady += (_, e) => versions.Add(e.Version);
        GivenOffer("1.3.0");

        UpdateState result = await service.CheckAsync();

        Assert.That(versions, Is.EqualTo(new[] { "1.3.0" }));
        Assert.That(result.AvailableVersion, Is.EqualTo("1.3.0"));
    }
}
