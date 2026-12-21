using System.IO;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.FileOperations;

/// <summary>
/// 實際使用執行環境的資源回收筒。每個測試結束前都把送進資源回收筒的項目還原並刪除，成功時不在資源回收筒留下項目；失敗時可能留下一個暫存檔。
/// </summary>
[TestFixture]
[Category("ShellIntegration")]
public sealed class ShellRecycleBinTests {
    private string folder = null!;

    [SetUp]
    public void SetUp() {
        folder = Path.Combine(Path.GetTempPath(), $"dk-shell-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
    }

    [TearDown]
    public void TearDown() {
        if (Directory.Exists(folder)) {
            Directory.Delete(folder, true);
        }
    }

    [Test]
    public async Task RestoreAsync_NewInstanceWithSavedToken_RestoresSameContentAsync() {
        string path = Path.Combine(folder, "probe.txt");
        await File.WriteAllTextAsync(path, "original");
        ShellRecycleBin first = new();

        RecycleResult recycled = await first.RecycleAsync(path);
        ShellRecycleBin afterRestart = new();
        RecycleRestoreOutcome restored = await afterRestart.RestoreAsync(recycled.Token!, path);

        using (Assert.EnterMultipleScope()) {
            Assert.That(recycled.Status, Is.EqualTo(RecycleStatus.Recycled));
            Assert.That(recycled.Token, Is.Not.Null.And.Not.Empty);
            Assert.That(restored.Status, Is.EqualTo(RecycleRestoreResult.Restored));
            Assert.That(restored.Token, Is.Null);
            Assert.That(File.Exists(path), Is.True);
            Assert.That(await File.ReadAllTextAsync(path), Is.EqualTo("original"));
            Assert.That(Directory.GetFiles(folder, "*.dkrestore-*"), Is.Empty);
        }
    }

    [Test]
    public async Task RestoreAsync_OriginalPathOccupied_DoesNotOverwriteAndLeavesNoResidueAsync() {
        string path = Path.Combine(folder, "probe.txt");
        await File.WriteAllTextAsync(path, "original");
        ShellRecycleBin bin = new();
        RecycleResult recycled = await bin.RecycleAsync(path);
        await File.WriteAllTextAsync(path, "occupant");

        RecycleRestoreOutcome occupied = await bin.RestoreAsync(recycled.Token!, path);
        string occupantContent = await File.ReadAllTextAsync(path);
        File.Delete(path);

        // 移開占用檔後以原權杖還原，讓項目離開資源回收筒，測試不在執行環境留下殘留。
        RecycleRestoreOutcome cleanup = await bin.RestoreAsync(recycled.Token!, path);

        using (Assert.EnterMultipleScope()) {
            Assert.That(occupied.Status, Is.EqualTo(RecycleRestoreResult.OriginalPathOccupied));
            Assert.That(occupied.Token, Is.Null);
            Assert.That(occupantContent, Is.EqualTo("occupant"));
            Assert.That(cleanup.Status, Is.EqualTo(RecycleRestoreResult.Restored));
            Assert.That(Directory.GetFiles(folder, "*.dkrestore-*"), Is.Empty);
        }
    }

    [Test]
    public async Task RestoreAsync_PathOccupiedAfterMoveToTemporaryName_SendsItemBackAndNewTokenRestoresLaterAsync() {
        string path = Path.Combine(folder, "probe.txt");
        await File.WriteAllTextAsync(path, "original");
        ShellRecycleBin bin = new();
        RecycleResult recycled = await bin.RecycleAsync(path);
        bin.BeforeRenameForTesting = occupiedPath => File.WriteAllText(occupiedPath, "occupant");

        RecycleRestoreOutcome sentBack = await bin.RestoreAsync(recycled.Token!, path);
        string occupantContent = await File.ReadAllTextAsync(path);
        string[] residueAfterSendBack = Directory.GetFiles(folder, "*.dkrestore-*");
        File.Delete(path);
        bin.BeforeRenameForTesting = null;
        RecycleRestoreOutcome restored = await new ShellRecycleBin().RestoreAsync(sentBack.Token!, path);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sentBack.Status, Is.EqualTo(RecycleRestoreResult.OriginalPathOccupied));
            Assert.That(sentBack.Token, Is.Not.Null.And.Not.Empty);
            Assert.That(sentBack.Token, Is.Not.EqualTo(recycled.Token));
            Assert.That(occupantContent, Is.EqualTo("occupant"));
            Assert.That(residueAfterSendBack, Is.Empty);
            Assert.That(restored.Status, Is.EqualTo(RecycleRestoreResult.Restored));
            Assert.That(await File.ReadAllTextAsync(path), Is.EqualTo("original"));
            Assert.That(Directory.GetFiles(folder, "*.dkrestore-*"), Is.Empty);
        }
    }

    [Test]
    public async Task RestoreAsync_PathOccupiedAndSendBackFails_ReturnsFailedAndKeepsItemAtTemporaryNameAsync() {
        string path = Path.Combine(folder, "probe.txt");
        await File.WriteAllTextAsync(path, "original");
        ShellRecycleBin bin = new();
        RecycleResult recycled = await bin.RecycleAsync(path);
        FileStream? locked = null;
        bin.BeforeRenameForTesting = occupiedPath => {
            File.WriteAllText(occupiedPath, "occupant");

            // 鎖住暫存名稱的項目，讓改名與送回資源回收筒都失敗。
            string temporaryPath = Directory.GetFiles(folder, "*.dkrestore-*").Single();
            locked = new FileStream(temporaryPath, FileMode.Open, FileAccess.Read, FileShare.None);
        };

        RecycleRestoreOutcome outcome;
        try {
            outcome = await bin.RestoreAsync(recycled.Token!, path);
        } finally {
            locked?.Dispose();
        }

        string[] residue = Directory.GetFiles(folder, "*.dkrestore-*");

        using (Assert.EnterMultipleScope()) {
            Assert.That(outcome.Status, Is.EqualTo(RecycleRestoreResult.Failed));
            Assert.That(outcome.Token, Is.Null);
            Assert.That(await File.ReadAllTextAsync(path), Is.EqualTo("occupant"));
            Assert.That(residue, Has.Length.EqualTo(1));
            Assert.That(await File.ReadAllTextAsync(residue[0]), Is.EqualTo("original"));
        }
    }

    [Test]
    public async Task RestoreAsync_InvalidToken_ReturnsNotFoundAsync() {
        ShellRecycleBin bin = new();

        RecycleRestoreOutcome restored = await bin.RestoreAsync("not-base64!", Path.Combine(folder, "x.txt"));

        Assert.That(restored.Status, Is.EqualTo(RecycleRestoreResult.NotFound));
    }

    [Test]
    public async Task RecycleAsync_Folder_RestoresFolderWithContentAsync() {
        string directory = Path.Combine(folder, "sub");
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "a.txt"), "inside");
        ShellRecycleBin bin = new();

        RecycleResult recycled = await bin.RecycleAsync(directory);
        RecycleRestoreOutcome restored = await bin.RestoreAsync(recycled.Token!, directory);

        using (Assert.EnterMultipleScope()) {
            Assert.That(recycled.Status, Is.EqualTo(RecycleStatus.Recycled));
            Assert.That(restored.Status, Is.EqualTo(RecycleRestoreResult.Restored));
            Assert.That(await File.ReadAllTextAsync(Path.Combine(directory, "a.txt")), Is.EqualTo("inside"));
        }
    }

    [Test]
    public async Task RestoreAsync_FolderPathWithTrailingSeparator_RestoresFolderAsync() {
        string directory = Path.Combine(folder, "sub");
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "a.txt"), "inside");
        ShellRecycleBin bin = new();

        RecycleResult recycled = await bin.RecycleAsync(directory);
        RecycleRestoreOutcome restored = await bin.RestoreAsync(recycled.Token!, directory + Path.DirectorySeparatorChar);

        using (Assert.EnterMultipleScope()) {
            Assert.That(recycled.Status, Is.EqualTo(RecycleStatus.Recycled));
            Assert.That(restored.Status, Is.EqualTo(RecycleRestoreResult.Restored));
            Assert.That(await File.ReadAllTextAsync(Path.Combine(directory, "a.txt")), Is.EqualTo("inside"));
        }
    }
}
