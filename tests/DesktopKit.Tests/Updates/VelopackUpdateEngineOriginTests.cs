using CloudyWing.DesktopKit.Updates;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

/// <summary>
/// 驗證已下載套件與更新來源的對應，以真正的 Velopack UpdateManager 執行。
/// </summary>
[TestFixture]
public sealed class VelopackUpdateEngineOriginTests {
    private static readonly UpdateSourceSelection SourceA = VelopackTestHost.Selection("a");
    private static readonly UpdateSourceSelection SourceB = VelopackTestHost.Selection("b");

    private VelopackTestHost host = null!;

    [SetUp]
    public void SetUp() {
        host = new VelopackTestHost();
    }

    [TearDown]
    public void TearDown() {
        host.Dispose();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task DownloadAsync_SameVersionFromOtherSource_DownloadsNewFileAsync(bool useNewEngine) {
        host.A.Publish("2.0.0");
        host.B.Publish("2.0.0");
        VelopackUpdateEngine first = host.CreateEngine();
        await DownloadLatestAsync(first, SourceA);
        VelopackUpdateEngine second = useNewEngine ? host.CreateEngine() : first;

        UpdateOffer? offer = await second.CheckAsync(SourceB, CancellationToken.None);
        bool isDownloaded = offer!.IsDownloaded;
        await second.DownloadAsync(offer, new ProgressRecorder(), CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(isDownloaded, Is.False);
            Assert.That(host.B.Downloads, Is.EqualTo(new[] { VelopackTestHost.FileNameOf("2.0.0") }));
            Assert.That(host.MarkerOf("2.0.0"), Is.EqualTo("B"));
        }
    }

    [TestCase(null)]
    [TestCase("{ not json")]
    [TestCase("null")]
    [TestCase("[1, 2]")]
    public async Task DownloadAsync_PendingPackageWithoutUsableOrigin_DownloadsAgainAsync(string? originContent) {
        host.PlacePackage("2.0.0", "A");
        if (originContent is not null) {
            File.WriteAllText(host.OriginPath, originContent);
        }

        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();

        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);
        bool isDownloaded = offer!.IsDownloaded;
        await engine.DownloadAsync(offer, new ProgressRecorder(), CancellationToken.None);
        UpdateOffer? again = await engine.CheckAsync(SourceB, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(isDownloaded, Is.False);
            Assert.That(host.MarkerOf("2.0.0"), Is.EqualTo("B"));
            Assert.That(again!.IsDownloaded, Is.True);
        }
    }

    [Test]
    public async Task DownloadAsync_SameSourceAfterRestart_SkipsTransferAndReports100Async() {
        host.A.Publish("2.0.0");
        await DownloadLatestAsync(host.CreateEngine(), SourceA);
        VelopackUpdateEngine restarted = host.CreateEngine();
        ProgressRecorder progress = new();

        UpdateOffer? offer = await restarted.CheckAsync(SourceA, CancellationToken.None);
        await restarted.DownloadAsync(offer!, progress, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(offer!.IsDownloaded, Is.True);
            Assert.That(host.A.Downloads, Has.Count.EqualTo(1));
            Assert.That(progress.Values, Is.EqualTo(new[] { 100 }));
        }
    }

    [Test]
    public async Task CheckAsync_PendingPackageFromOtherSource_IsNotUsedAsDeltaBaseAsync() {
        host.A.Publish("2.0.0");
        host.B.Publish("2.0.0", isDelta: true);
        host.B.Publish("3.0.0", isDelta: true);
        host.B.Publish("3.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        await DownloadLatestAsync(engine, SourceA);

        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);
        await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(offer!.Source!.DeltasToTarget, Is.Empty);
            Assert.That(host.B.Downloads, Is.EqualTo(new[] { VelopackTestHost.FileNameOf("3.0.0") }));
        }
    }

    [Test]
    public async Task CheckAsync_ForeignPendingPackage_KeepsInstalledAndOlderPackagesAsync() {
        host.PlacePackage("0.9.0", "OLD");
        host.PlacePackage("1.0.0", "INSTALLED");
        host.PlacePackage("2.0.0", "A");
        host.B.Publish("3.0.0");

        await host.CreateEngine().CheckAsync(SourceB, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(host.MarkerOf("0.9.0"), Is.EqualTo("OLD"));
            Assert.That(host.MarkerOf("1.0.0"), Is.EqualTo("INSTALLED"));
            Assert.That(host.MarkerOf("2.0.0"), Is.Null);
        }
    }

    [TestCase("a", true)]
    [TestCase("b", false)]
    public async Task CheckAsync_InstalledPackageWithOrigin_UsesDeltaOnlyForSameSourceAsync(string name, bool expectsDelta) {
        host.A.Publish("2.0.0");
        await DownloadLatestAsync(host.CreateEngine(), SourceA);
        host.InstalledVersion = "2.0.0";
        VelopackTestHost.MemoryUpdateSource next = name == "a" ? host.A : host.B;
        next.Publish("3.0.0", isDelta: true);
        next.Publish("3.0.0");

        UpdateOffer? offer = await host.CreateEngine().CheckAsync(VelopackTestHost.Selection(name), CancellationToken.None);

        Assert.That(offer!.Source!.DeltasToTarget.Any(), Is.EqualTo(expectsDelta));
    }

    [Test]
    public async Task CheckAsync_InstalledPackageWithoutOrigin_OffersDeltaAsync() {
        host.PlacePackage("1.0.0", "INSTALLED");
        host.B.Publish("2.0.0", isDelta: true);
        host.B.Publish("2.0.0");

        UpdateOffer? offer = await host.CreateEngine().CheckAsync(SourceB, CancellationToken.None);

        Assert.That(offer!.Source!.DeltasToTarget, Is.Not.Empty);
    }

    [Test]
    [Platform("Win", Reason = "只有 Windows 會因檔案被占用而無法刪除。")]
    public async Task CheckAsync_ForeignPendingPackageCannotBeDeleted_ThrowsAsync() {
        host.PlacePackage("2.0.0", "A");
        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();

        using (LockAgainstDelete("2.0.0")) {
            await Assert.CatchAsync(async () => await engine.CheckAsync(SourceB, CancellationToken.None));
            Assert.That(engine.FindPendingOffer(SourceB), Is.Null);
        }

        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);
        Assert.That(offer!.IsDownloaded, Is.False);
    }

    [Test]
    [Platform("Win", Reason = "只有 Windows 會因檔案被占用而無法刪除。")]
    public async Task DownloadAsync_ForeignTargetCannotBeDeleted_ThrowsWithoutTransferAsync() {
        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);
        host.PlacePackage("2.0.0", "A");

        using (LockAgainstDelete("2.0.0")) {
            await Assert.CatchAsync(async () => await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None));
            await Assert.CatchAsync(async () => await engine.CheckAsync(SourceB, CancellationToken.None));
            Assert.That(engine.FindPendingOffer(SourceB), Is.Null);
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(host.B.Downloads, Is.Empty);
            Assert.That(host.MarkerOf("2.0.0"), Is.EqualTo("A"));
        }

        // 失敗時已釋放更新鎖，檔案解除占用後可以正常下載。
        await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None);
        Assert.That(host.MarkerOf("2.0.0"), Is.EqualTo("B"));
    }

    [Test]
    public async Task DownloadAsync_Completed_DoesNotStoreSourceUrlAsync() {
        host.A.Publish("2.0.0");

        await DownloadLatestAsync(host.CreateEngine(), SourceA);

        string record = await File.ReadAllTextAsync(host.OriginPath);
        using (Assert.EnterMultipleScope()) {
            Assert.That(record, Does.Contain(VelopackTestHost.FileNameOf("2.0.0")));
            Assert.That(record, Does.Contain(VelopackTestHost.HashOf(SourceA)));
            Assert.That(record, Does.Not.Contain("a.example"));
        }
    }

    [Test]
    public async Task DownloadAsync_OriginCannotBeWritten_ThrowsAsync() {
        host.B.Publish("2.0.0");
        host.B.Downloaded = BlockOriginFile;
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);

        await Assert.CatchAsync(async () => await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None));

        Assert.That(host.IsUpdateLockHeld(), Is.False);
        UpdateOffer? again = await engine.CheckAsync(SourceB, CancellationToken.None);
        Assert.That(again!.IsDownloaded, Is.False);
    }

    [Test]
    public async Task DownloadAsync_StaleOrigin_IsClearedBeforeTransferAsync() {
        host.A.Publish("2.0.0");
        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        await DownloadLatestAsync(engine, SourceA);
        File.Delete(host.PackagePath("2.0.0"));
        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);
        string? originBeforeTransfer = null;
        host.B.Downloaded = () => originBeforeTransfer = File.ReadAllText(host.OriginPath);

        await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(originBeforeTransfer, Does.Not.Contain(VelopackTestHost.HashOf(SourceA)));
            Assert.That(originBeforeTransfer, Does.Not.Contain(VelopackTestHost.FileNameOf("2.0.0")));
        }
    }

    [TestCase(@"..\outside-full.nupkg", IncludePlatform = "Win", Reason = "反斜線只有在 Windows 是路徑分隔字元。")]
    [TestCase("sub/outside-full.nupkg")]
    public async Task DownloadAsync_TargetNameWithPath_StaysInPackagesDirectoryAsync(string fileName) {
        host.B.Publish("2.0.0", fileName: fileName);
        VelopackUpdateEngine engine = host.CreateEngine();

        await DownloadLatestAsync(engine, SourceB);

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.Exists(Path.Combine(host.PackagesDir, "outside-full.nupkg")), Is.True);
            Assert.That(File.Exists(Path.Combine(host.PackagesDir, "..", "outside-full.nupkg")), Is.False);
        }
    }

    [TestCase("sub/")]
    [TestCase("sub/.")]
    [TestCase("sub/..")]
    [TestCase("https://cdn.example/files/App-2.0.0-full.nupkg?token=x")]
    [TestCase("App-2.0.0-full.zip")]
    public async Task DownloadAsync_TargetWithoutUsableFileName_ThrowsWithoutTransferAsync(string fileName) {
        host.B.Publish("2.0.0", fileName: fileName);
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None)
        );
        Assert.That(host.B.Downloads, Is.Empty);
    }

    [Test]
    public async Task ApplyAndRestart_AbsoluteUrlFileName_AppliesLocalPackageAsync() {
        const string Url = "https://cdn.example/files/App-2.0.0-full.nupkg";
        host.B.Publish("2.0.0", fileName: Url);
        await DownloadLatestAsync(host.CreateEngine(), SourceB);
        VelopackUpdateEngine restarted = host.CreateEngine();

        UpdateOffer? offer = await restarted.CheckAsync(SourceB, CancellationToken.None);
        bool isDownloaded = offer!.IsDownloaded;
        await restarted.DownloadAsync(offer, new ProgressRecorder(), CancellationToken.None);
        restarted.ApplyAndRestart(offer);

        using (Assert.EnterMultipleScope()) {
            Assert.That(isDownloaded, Is.True);
            Assert.That(host.B.Downloads, Has.Count.EqualTo(1));
            Assert.That(host.Launches.Single(), Does.Contain("--package").And.Contain(host.PackagePath("2.0.0")));
        }
    }

    [TestCase("other source")]
    [TestCase("deleted")]
    [TestCase("unrecorded")]
    public async Task DownloadAsync_DeltaBaseChangedAfterCheck_DownloadsFullPackageAsync(string change) {
        UpdateOffer offer = await CheckWithPendingDeltaBaseAsync();
        if (change == "other source") {
            host.A.Publish("2.0.0");
            await DownloadLatestAsync(host.CreateEngine(), SourceA);
        } else if (change == "deleted") {
            File.Delete(host.PackagePath("2.0.0"));
        } else {
            File.Delete(host.OriginPath);
        }
        host.B.Downloads.Clear();

        await host.CreateEngine().DownloadAsync(offer, new ProgressRecorder(), CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(host.B.Downloads, Is.EqualTo(new[] { VelopackTestHost.FileNameOf("3.0.0") }));
            Assert.That(host.MarkerOf("3.0.0"), Is.EqualTo("B"));
        }
    }

    [Test]
    public async Task DownloadAsync_DeltaBaseUnchanged_TransfersDeltaAsync() {
        UpdateOffer offer = await CheckWithPendingDeltaBaseAsync();

        await host.CreateEngine().DownloadAsync(offer, new ProgressRecorder(), CancellationToken.None);

        Assert.That(host.B.Downloads, Does.Contain(VelopackTestHost.FileNameOf("3.0.0", isDelta: true)));
    }

    [TestCase("{ not json", false)]
    [TestCase("null", false)]
    [TestCase("{ not json", true)]
    public async Task CheckAsync_UnreadableOrigin_DoesNotUseInstalledPackageAsDeltaBaseAsync(
        string originContent,
        bool hasForeignPending
    ) {
        host.PlacePackage("1.0.0", "INSTALLED");
        if (hasForeignPending) {
            host.PlacePackage("1.5.0", "A");
        }
        File.WriteAllText(host.OriginPath, originContent);
        host.B.Publish("2.0.0", isDelta: true);
        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();

        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);
        UpdateOffer? again = await engine.CheckAsync(SourceB, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(offer!.Source!.DeltasToTarget, Is.Empty);
            Assert.That(again!.Source!.DeltasToTarget, Is.Empty);
        }
    }

    [Test]
    public async Task CheckAsync_OriginFileCannotBeRead_DoesNotUseInstalledPackageAsDeltaBaseAsync() {
        host.PlacePackage("1.0.0", "INSTALLED");
        File.WriteAllText(host.OriginPath, "{}");
        host.B.Publish("2.0.0", isDelta: true);
        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        using FileStream held = new(host.OriginPath, FileMode.Open, FileAccess.Read, FileShare.None);

        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);

        Assert.That(offer!.Source!.DeltasToTarget, Is.Empty);
    }

    [Test]
    public async Task CheckAsync_OriginFileWithoutEntry_OffersDeltaAsync() {
        host.PlacePackage("1.0.0", "INSTALLED");
        File.WriteAllText(host.OriginPath, "{}");
        host.B.Publish("2.0.0", isDelta: true);
        host.B.Publish("2.0.0");

        UpdateOffer? offer = await host.CreateEngine().CheckAsync(SourceB, CancellationToken.None);

        Assert.That(offer!.Source!.DeltasToTarget, Is.Not.Empty);
    }

    [Test]
    public async Task DownloadAsync_RecordedFileHoldsOtherVersion_DownloadsAgainAsync() {
        host.B.Publish("2.0.0");
        await DownloadLatestAsync(host.CreateEngine(), SourceB);
        host.B.Publish("3.0.0", fileName: VelopackTestHost.FileNameOf("2.0.0"));

        await DownloadLatestAsync(host.CreateEngine(), SourceB);

        Assert.That(host.B.Downloads, Has.Count.EqualTo(2));
    }

    [Test]
    public async Task DownloadAsync_TargetNameOfRecordedInstalledPackage_ThrowsAndKeepsItAsync() {
        host.B.Publish("2.0.0");
        await DownloadLatestAsync(host.CreateEngine(), SourceB);
        host.InstalledVersion = "2.0.0";
        host.B.Publish("3.0.0", fileName: VelopackTestHost.FileNameOf("2.0.0"));
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None)
        );
        Assert.That(host.B.Downloads, Has.Count.EqualTo(1));
    }

    [Test]
    [Platform("Win", Reason = "更新鎖在 Linux 為 POSIX 鎖，同一處理序內無法由另一個檔案控制代碼偵測或占用。")]
    public async Task DownloadAsync_Completed_RecordsOriginWhileHoldingUpdateLockAsync() {
        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        bool? isLockHeld = null;
        engine.BeforeOriginRecorded = () => isLockHeld = host.IsUpdateLockHeld();

        await DownloadLatestAsync(engine, SourceB);

        using (Assert.EnterMultipleScope()) {
            Assert.That(isLockHeld, Is.True);
            Assert.That(host.IsUpdateLockHeld(), Is.False);
        }
    }

    [Test]
    [Platform("Win", Reason = "更新鎖在 Linux 為 POSIX 鎖，同一處理序內無法由另一個檔案控制代碼偵測或占用。")]
    public async Task DownloadAsync_UpdateLockHeld_KeepsFileAndRecordUntilReleasedAsync() {
        host.A.Publish("2.0.0");
        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);
        await DownloadLatestAsync(host.CreateEngine(), SourceA);
        string record = await File.ReadAllTextAsync(host.OriginPath);

        using (host.HoldUpdateLock()) {
            await Assert.CatchAsync(async () => await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None));
            using (Assert.EnterMultipleScope()) {
                Assert.That(host.MarkerOf("2.0.0"), Is.EqualTo("A"));
                Assert.That(File.ReadAllText(host.OriginPath), Is.EqualTo(record));
                Assert.That(host.B.Downloads, Is.Empty);
            }
        }

        await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None);
        Assert.That(host.MarkerOf("2.0.0"), Is.EqualTo("B"));
    }

    [Test]
    public async Task DownloadAsync_CancelledDuringTransfer_LeavesNoOriginAsync() {
        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);
        using CancellationTokenSource cancellation = new();
        host.B.Downloaded = () => {
            cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
        };

        await Assert.CatchAsync<OperationCanceledException>(
            async () => await engine.DownloadAsync(offer!, new ProgressRecorder(), cancellation.Token)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.Exists(host.OriginPath), Is.False);
            Assert.That(host.MarkerOf("2.0.0"), Is.Null);
            Assert.That(host.IsUpdateLockHeld(), Is.False);
        }
    }

    [Test]
    public async Task ApplyAndRestart_MatchingOrigin_AppliesThatPackageAsync() {
        host.A.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer offer = await DownloadLatestAsync(engine, SourceA);

        engine.ApplyAndRestart(offer);

        Assert.That(host.Launches.Single(), Does.Contain("--package").And.Contain(host.PackagePath("2.0.0")));
    }

    [Test]
    public async Task ApplyAndRestart_FileReplacedByOtherSource_ThrowsInvalidOperationExceptionAsync() {
        host.A.Publish("2.0.0");
        host.B.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer offerFromA = await DownloadLatestAsync(engine, SourceA);
        await DownloadLatestAsync(engine, SourceB);

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<InvalidOperationException>(() => engine.ApplyAndRestart(offerFromA));
            Assert.Throws<InvalidOperationException>(() => engine.ApplyOnExit(offerFromA));
        }
        Assert.That(host.Launches, Is.Empty);
    }

    [Test]
    public async Task ApplyOnExit_PackageMissing_ThrowsInvalidOperationExceptionAsync() {
        host.A.Publish("2.0.0");
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer offer = await DownloadLatestAsync(engine, SourceA);
        File.Delete(host.PackagePath("2.0.0"));

        Assert.Throws<InvalidOperationException>(() => engine.ApplyOnExit(offer));
        Assert.That(host.Launches, Is.Empty);
    }

    [Test]
    public async Task DownloadAsync_TargetNameOfInstalledPackage_ThrowsAndKeepsItAsync() {
        host.PlacePackage("1.0.0", "INSTALLED");
        host.B.Publish("2.0.0", fileName: VelopackTestHost.FileNameOf("1.0.0"));
        VelopackUpdateEngine engine = host.CreateEngine();
        UpdateOffer? offer = await engine.CheckAsync(SourceB, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None)
        );
        Assert.That(host.MarkerOf("1.0.0"), Is.EqualTo("INSTALLED"));
    }

    private async Task<UpdateOffer> CheckWithPendingDeltaBaseAsync() {
        // 來源 B 先下載 2.0.0 作為待套用的基底，再發佈 3.0.0 的完整與差異套件並檢查。
        host.B.Publish("2.0.0");
        await DownloadLatestAsync(host.CreateEngine(), SourceB);
        host.B.Publish("3.0.0", isDelta: true);
        host.B.Publish("3.0.0");
        UpdateOffer? offer = await host.CreateEngine().CheckAsync(SourceB, CancellationToken.None);
        Assert.That(offer!.Source!.DeltasToTarget, Is.Not.Empty);
        return offer;
    }

    private static async Task<UpdateOffer> DownloadLatestAsync(VelopackUpdateEngine engine, UpdateSourceSelection source) {
        UpdateOffer? offer = await engine.CheckAsync(source, CancellationToken.None);
        await engine.DownloadAsync(offer!, new ProgressRecorder(), CancellationToken.None);
        return offer!;
    }

    private FileStream LockAgainstDelete(string version) {
        return new FileStream(host.PackagePath(version), FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    private void BlockOriginFile() {
        File.Delete(host.OriginPath);
        Directory.CreateDirectory(host.OriginPath);
    }

    private sealed class ProgressRecorder : IProgress<int> {
        public List<int> Values { get; } = [];

        public void Report(int value) {
            Values.Add(value);
        }
    }
}
