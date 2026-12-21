using CloudyWing.DesktopKit.Updates;
using NUnit.Framework;
using Velopack;

namespace CloudyWing.DesktopKit.Tests.Updates;

/// <summary>
/// 只驗證未安裝環境的行為，真實的下載與套用需要安裝版，無法在單元測試中驗證。
/// </summary>
[TestFixture]
public sealed class VelopackUpdateEngineTests {
    private static readonly UpdateSourceSelection Source = new() {
        Kind = UpdateSourceKind.GitHub,
        Location = new Uri("https://github.com/example/app")
    };

    [Test]
    public void IsInstalled_NotInstalledEnvironment_ReturnsFalse() {
        VelopackUpdateEngine engine = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(engine.IsInstalled, Is.False);
            Assert.That(engine.HasPendingUpdate, Is.False);
            Assert.That(engine.CurrentVersion, Is.Not.Empty);
        }
    }

    [Test]
    public async Task CheckAsync_NotInstalledEnvironment_ReturnsNullWithoutConnecting() {
        VelopackUpdateEngine engine = new();

        UpdateOffer? offer = await engine.CheckAsync(Source, CancellationToken.None);

        Assert.That(offer, Is.Null);
    }

    [Test]
    public void ApplyAndRestart_NotInstalledEnvironment_ThrowsInvalidOperationException() {
        VelopackUpdateEngine engine = new();

        Assert.Throws<InvalidOperationException>(() => engine.ApplyAndRestart(new UpdateOffer { Version = "1.2.3" }));
    }

    [Test]
    public void ApplyOnExit_NotInstalledEnvironment_DoesNotThrow() {
        VelopackUpdateEngine engine = new();

        Assert.DoesNotThrow(() => engine.ApplyOnExit(null));
    }

    [Test]
    public void CreateOffer_WithNotesMarkdown_SetsReleaseNotes() {
        UpdateInfo info = CreateInfo("1.2.3", "- 修正問題\n- 新增功能");

        UpdateOffer offer = VelopackUpdateEngine.CreateOffer(info);

        using (Assert.EnterMultipleScope()) {
            Assert.That(offer.Version, Is.EqualTo("1.2.3"));
            Assert.That(offer.ReleaseNotes, Is.EqualTo("- 修正問題\n- 新增功能"));
        }
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  \r\n ")]
    public void CreateOffer_BlankNotes_ReleaseNotesNull(string? notes) {
        UpdateInfo info = CreateInfo("1.2.3", notes);

        UpdateOffer offer = VelopackUpdateEngine.CreateOffer(info);

        Assert.That(offer.ReleaseNotes, Is.Null);
    }

    private static UpdateInfo CreateInfo(string version, string? notes) {
        VelopackAsset target = new() {
            PackageId = "Example",
            Version = SemanticVersion.Parse(version),
            Type = VelopackAssetType.Full,
            FileName = $"Example-{version}-full.nupkg",
            NotesMarkdown = notes ?? ""
        };

        return new UpdateInfo(target, false, null!, []);
    }
}
