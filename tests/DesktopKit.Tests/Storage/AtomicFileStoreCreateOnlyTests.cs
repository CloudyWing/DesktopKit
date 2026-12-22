using System.Text;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class AtomicFileStoreCreateOnlyTests {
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
    public async Task WriteAsync_CreateOnlyAndFileMissing_SavesAsync() {
        AtomicFileStore store = new(rootDirectory);
        byte[] content = Bytes("created");

        AtomicWriteResult result = await store.WriteAsync("a.json", content, new AtomicWriteOptions { CreateOnly = true });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(content)));
            Assert.That(File.ReadAllBytes(Path.Combine(rootDirectory, "a.json")), Is.EqualTo(content));
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_CreateOnlyAndFileExists_ReturnsConflictWithCurrentHashAsync() {
        AtomicFileStore store = new(rootDirectory);
        byte[] original = Bytes("original");
        File.WriteAllBytes(Path.Combine(rootDirectory, "a.json"), original);
        int validateCalls = 0;
        AtomicWriteOptions options = new() {
            CreateOnly = true,
            Validate = _ => {
                validateCalls++;
                return true;
            }
        };

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("new"), options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Conflict));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(original)));
            Assert.That(File.ReadAllBytes(Path.Combine(rootDirectory, "a.json")), Is.EqualTo(original));
            Assert.That(validateCalls, Is.Zero);
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_CreateOnlyAndFileAppearsBeforeCommit_ReturnsConflictAsync() {
        byte[] external = Bytes("written by someone else");
        string targetPath = Path.Combine(rootDirectory, "a.json");
        AtomicFileStore store = new(rootDirectory, null, _ => File.WriteAllBytes(targetPath, external));

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("mine"), new AtomicWriteOptions { CreateOnly = true });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Conflict));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(external)));
            Assert.That(File.ReadAllBytes(targetPath), Is.EqualTo(external));
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_CreateOnlyConcurrent20_OnlyOneSavedAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteOptions options = new() { CreateOnly = true };
        List<byte[]> inputs = [.. Enumerable.Range(0, 20).Select(i => Bytes($"writer-{i:D2}"))];

        AtomicWriteResult[] results = await Task.WhenAll(inputs.Select(input => store.WriteAsync("a.json", input, options)));

        byte[] final = File.ReadAllBytes(Path.Combine(rootDirectory, "a.json"));
        using (Assert.EnterMultipleScope()) {
            Assert.That(results.Count(result => result.Status == AtomicWriteStatus.Saved), Is.EqualTo(1));
            Assert.That(results.Count(result => result.Status == AtomicWriteStatus.Conflict), Is.EqualTo(19));
            AtomicWriteResult saved = results.Single(result => result.Status == AtomicWriteStatus.Saved);
            Assert.That(saved.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(final)));
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_CreateOnlyAndValidateFalse_ReturnsValidationFailedAndCreatesNothingAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteOptions options = new() { CreateOnly = true, Validate = _ => false };

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("new"), options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.ValidationFailed));
            Assert.That(File.Exists(Path.Combine(rootDirectory, "a.json")), Is.False);
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_CreateOnlyFalseAndFileExists_StillOverwritesAsync() {
        AtomicFileStore store = new(rootDirectory);
        File.WriteAllBytes(Path.Combine(rootDirectory, "a.json"), Bytes("old"));

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("new"), new AtomicWriteOptions { CreateOnly = false });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.ReadAllText(Path.Combine(rootDirectory, "a.json")), Is.EqualTo("new"));
        }
    }

    [Test]
    public async Task WriteAsync_DefaultOptions_LeavesOnlyTargetFileAsync() {
        AtomicFileStore store = new(rootDirectory);
        await store.WriteAsync("a.json", Bytes("v1"));

        await store.WriteAsync("a.json", Bytes("v2"));

        Assert.That(
            Directory.GetFileSystemEntries(rootDirectory).Select(Path.GetFileName),
            Is.EqualTo(new[] { "a.json" })
        );
    }

    [Test]
    public async Task WriteAsync_CreateOnlyAndTargetIsDirectory_ThrowsInsteadOfConflictAsync() {
        AtomicFileStore store = new(rootDirectory);
        string targetPath = Path.Combine(rootDirectory, "a.json");
        Directory.CreateDirectory(targetPath);

        Exception? exception = null;
        try {
            await store.WriteAsync("a.json", Bytes("new"), new AtomicWriteOptions { CreateOnly = true });
        } catch (Exception caught) {
            exception = caught;
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(exception, Is.InstanceOf<IOException>().Or.InstanceOf<UnauthorizedAccessException>());
            Assert.That(File.Exists(targetPath), Is.False);
            Assert.That(Directory.Exists(targetPath), Is.True);
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_CreateOnlyWithExpectedSha256_ThrowsArgumentExceptionAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteOptions options = new() { CreateOnly = true, ExpectedSha256 = AtomicFileStore.ComputeSha256(Bytes("x")) };

        await Assert.ThrowsAsync<ArgumentException>(async () => await store.WriteAsync("a.json", Bytes("new"), options));

        Assert.That(File.Exists(Path.Combine(rootDirectory, "a.json")), Is.False);
    }

    [Test]
    public async Task WriteAsync_CreateOnlyWithBackup_ThrowsArgumentExceptionAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteOptions options = new() { CreateOnly = true, BackupRelativePath = "backup/a.bak" };

        await Assert.ThrowsAsync<ArgumentException>(async () => await store.WriteAsync("a.json", Bytes("new"), options));

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.Exists(Path.Combine(rootDirectory, "a.json")), Is.False);
            Assert.That(Directory.Exists(Path.Combine(rootDirectory, "backup")), Is.False);
        }
    }

    [Test]
    public void AtomicWriteOptions_Defaults_KeepPreviousBehavior() {
        AtomicWriteOptions options = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(options.CreateOnly, Is.False);
            Assert.That(options.BackupRelativePath, Is.Null);
            Assert.That(options.ExpectedSha256, Is.Null);
            Assert.That(options.Validate, Is.Null);
        }
    }

    private static byte[] Bytes(string text) {
        return Encoding.UTF8.GetBytes(text);
    }

    private void AssertNoTemporaryFiles() {
        Assert.That(Directory.GetFiles(workDirectory, "*.tmp", SearchOption.AllDirectories), Is.Empty);
    }
}
