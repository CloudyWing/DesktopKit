using System.Text;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class AtomicFileStoreBackupTests {
    private string workDirectory = null!;
    private string rootDirectory = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        rootDirectory = Path.Combine(workDirectory, "root");
        Directory.CreateDirectory(rootDirectory);
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public async Task WriteAsync_BackupConfiguredAndFileExists_KeepsPreviousVersionAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteOptions options = new() { BackupRelativePath = Path.Combine("backup", "a.bak") };
        string targetPath = Path.Combine(rootDirectory, "a.json");
        string backupPath = Path.Combine(rootDirectory, "backup", "a.bak");
        await store.WriteAsync("a.json", Bytes("v1"));

        AtomicWriteResult second = await store.WriteAsync("a.json", Bytes("v2"), options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.ReadAllText(backupPath), Is.EqualTo("v1"));
            Assert.That(File.ReadAllText(targetPath), Is.EqualTo("v2"));
        }

        await store.WriteAsync("a.json", Bytes("v3"), options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.ReadAllText(backupPath), Is.EqualTo("v2"));
            Assert.That(File.ReadAllText(targetPath), Is.EqualTo("v3"));
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_BackupConfiguredAndFileMissing_DoesNotCreateBackupAndKeepsOldBackupAsync() {
        AtomicFileStore store = new(rootDirectory);
        string backupPath = Path.Combine(rootDirectory, "a.bak");
        File.WriteAllBytes(backupPath, Bytes("old backup"));

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("first"), new AtomicWriteOptions { BackupRelativePath = "a.bak" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.ReadAllText(backupPath), Is.EqualTo("old backup"));
            Assert.That(File.ReadAllText(Path.Combine(rootDirectory, "a.json")), Is.EqualTo("first"));
        }
    }

    [Test]
    public async Task WriteAsync_BackupConfiguredAndFileMissingWithoutBackup_CreatesNoBackupAsync() {
        AtomicFileStore store = new(rootDirectory);

        await store.WriteAsync("a.json", Bytes("first"), new AtomicWriteOptions { BackupRelativePath = Path.Combine("backup", "a.bak") });

        Assert.That(Directory.Exists(Path.Combine(rootDirectory, "backup")), Is.False);
    }

    [Test]
    public async Task WriteAsync_BackupWithMatchingExpectedSha256_SavesAndBacksUpAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteResult first = await store.WriteAsync("a.json", Bytes("v1"));
        AtomicWriteOptions options = new() { ExpectedSha256 = first.Sha256, BackupRelativePath = "a.bak" };

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("v2"), options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.ReadAllText(Path.Combine(rootDirectory, "a.bak")), Is.EqualTo("v1"));
            Assert.That(File.ReadAllText(Path.Combine(rootDirectory, "a.json")), Is.EqualTo("v2"));
        }
    }

    [TestCase("conflict")]
    [TestCase("validation")]
    [TestCase("canceled")]
    [TestCase("beforeCommit")]
    public async Task WriteAsync_BackupConfiguredAndNotSaved_DoesNotTouchBackupAsync(string scenario) {
        byte[] original = Bytes("original");
        byte[] oldBackup = Bytes("old backup");
        string targetPath = Path.Combine(rootDirectory, "a.json");
        string backupDirectory = Path.Combine(rootDirectory, "backup");
        string backupPath = Path.Combine(backupDirectory, "a.bak");
        File.WriteAllBytes(targetPath, original);
        AtomicFileStore store = scenario == "beforeCommit"
            ? new AtomicFileStore(rootDirectory, null, _ => throw new IOException("simulated interruption"))
            : new AtomicFileStore(rootDirectory);
        AtomicWriteOptions options = new() {
            BackupRelativePath = Path.Combine("backup", "a.bak"),
            ExpectedSha256 = scenario == "conflict" ? AtomicFileStore.ComputeSha256(Bytes("someone else")) : null,
            Validate = scenario == "validation" ? _ => false : null
        };
        using CancellationTokenSource cancellation = new();
        if (scenario == "canceled") {
            await cancellation.CancelAsync();
        }

        // 備份父目錄原本不存在時，未寫入的情境不得建立它；原本存在備份檔時位元組不得改變。
        for (int round = 0; round < 2; round++) {
            if (round == 1) {
                Directory.CreateDirectory(backupDirectory);
                File.WriteAllBytes(backupPath, oldBackup);
            }

            try {
                await store.WriteAsync("a.json", Bytes("new"), options, cancellation.Token);
            } catch (Exception exception) when (exception is IOException or OperationCanceledException) {
                // 擲出例外的情境同樣必須維持備份不變。
            }

            using (Assert.EnterMultipleScope()) {
                Assert.That(File.ReadAllBytes(targetPath), Is.EqualTo(original));
                if (round == 0) {
                    Assert.That(Directory.Exists(backupDirectory), Is.False);
                } else {
                    Assert.That(File.ReadAllBytes(backupPath), Is.EqualTo(oldBackup));
                }
            }
        }
        AssertNoTemporaryFiles();
    }

    [TestCase("..\\outside.bak")]
    [TestCase("../outside.bak")]
    [TestCase("ABSOLUTE")]
    [TestCase(" ")]
    [TestCase("")]
    [TestCase("./a.json")]
    [TestCase("A.JSON")]
    public async Task WriteAsync_InvalidBackupPath_ThrowsArgumentExceptionAsync(string backupPath) {
        Assume.That((backupPath != "A.JSON" && backupPath != "..\\outside.bak") || OperatingSystem.IsWindows());
        AtomicFileStore store = new(rootDirectory);
        string targetPath = Path.Combine(rootDirectory, "a.json");
        File.WriteAllBytes(targetPath, Bytes("original"));
        string resolved = backupPath == "ABSOLUTE" ? Path.Combine(workDirectory, "absolute.bak") : backupPath;
        AtomicWriteOptions options = new() { BackupRelativePath = resolved };

        await Assert.ThrowsAsync<ArgumentException>(async () => await store.WriteAsync("a.json", Bytes("new"), options));

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.ReadAllText(targetPath), Is.EqualTo("original"));
            Assert.That(File.Exists(Path.Combine(workDirectory, "outside.bak")), Is.False);
            Assert.That(File.Exists(Path.Combine(workDirectory, "absolute.bak")), Is.False);
            Assert.That(Directory.GetFileSystemEntries(rootDirectory).Select(Path.GetFileName), Is.EqualTo(new[] { "a.json" }));
        }
    }

    private static byte[] Bytes(string text) {
        return Encoding.UTF8.GetBytes(text);
    }

    private void AssertNoTemporaryFiles() {
        Assert.That(Directory.GetFiles(workDirectory, "*.tmp", SearchOption.AllDirectories), Is.Empty);
    }
}
