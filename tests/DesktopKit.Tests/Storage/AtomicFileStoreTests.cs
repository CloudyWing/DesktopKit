using System.Text;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class AtomicFileStoreTests {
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
    public async Task WriteAsync_NewFile_ReturnsSavedWithHashAndWritesContentAsync() {
        AtomicFileStore store = new(rootDirectory);
        byte[] content = Bytes("hello");

        AtomicWriteResult result = await store.WriteAsync("a.json", content);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(content)));
            Assert.That(File.ReadAllBytes(Path.Combine(rootDirectory, "a.json")), Is.EqualTo(content));
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_ExistingFile_OverwritesContentAsync() {
        AtomicFileStore store = new(rootDirectory);
        await store.WriteAsync("a.json", Bytes("old"));

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("new"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.ReadAllText(Path.Combine(rootDirectory, "a.json")), Is.EqualTo("new"));
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_NestedRelativePath_CreatesParentDirectoriesAsync() {
        AtomicFileStore store = new(rootDirectory);
        string relativePath = Path.Combine("one", "two", "a.json");

        AtomicWriteResult result = await store.WriteAsync(relativePath, Bytes("x"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.Exists(Path.Combine(rootDirectory, relativePath)), Is.True);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task WriteAsync_ExpectedSha256Matches_ReturnsSavedAsync(bool lowerCase) {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteResult first = await store.WriteAsync("a.json", Bytes("old"));
        string expected = lowerCase ? first.Sha256!.ToLowerInvariant() : first.Sha256!;

        AtomicWriteResult result = await store.WriteAsync(
            "a.json",
            Bytes("new"),
            new AtomicWriteOptions { ExpectedSha256 = expected }
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.ReadAllText(Path.Combine(rootDirectory, "a.json")), Is.EqualTo("new"));
        }
    }

    [Test]
    public async Task WriteAsync_NoExpectedSha256_SavesEvenIfContentDiffersAsync() {
        AtomicFileStore store = new(rootDirectory);
        File.WriteAllText(Path.Combine(rootDirectory, "a.json"), "changed elsewhere");

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("new"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.ReadAllText(Path.Combine(rootDirectory, "a.json")), Is.EqualTo("new"));
        }
    }

    [Test]
    public async Task ReadAndReadAsync_ExistingFile_ReturnContentAndHashAsync() {
        AtomicFileStore store = new(rootDirectory);
        byte[] content = Bytes("{\"a\":1}");
        File.WriteAllBytes(Path.Combine(rootDirectory, "a.json"), content);

        FileReadResult sync = store.Read("a.json");
        FileReadResult async = await store.ReadAsync("a.json");

        using (Assert.EnterMultipleScope()) {
            Assert.That(sync.Exists, Is.True);
            Assert.That(sync.Content, Is.EqualTo(content));
            Assert.That(sync.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(content)));
            Assert.That(async.Exists, Is.True);
            Assert.That(async.Content, Is.EqualTo(content));
            Assert.That(async.Sha256, Is.EqualTo(sync.Sha256));
        }
    }

    [Test]
    public async Task ReadAndReadAsync_MissingFile_ReturnNotExistsWithoutCreatingFileAsync() {
        AtomicFileStore store = new(Path.Combine(rootDirectory, "not-created-yet"));

        FileReadResult sync = store.Read("a.json");
        FileReadResult async = await store.ReadAsync("a.json");

        using (Assert.EnterMultipleScope()) {
            Assert.That(sync.Exists, Is.False);
            Assert.That(sync.Content, Is.Empty);
            Assert.That(sync.Sha256, Is.Null);
            Assert.That(async.Exists, Is.False);
            Assert.That(async.Content, Is.Empty);
            Assert.That(async.Sha256, Is.Null);
            Assert.That(Directory.Exists(Path.Combine(rootDirectory, "not-created-yet")), Is.False);
        }
    }

    [Test]
    public void ComputeSha256_KnownInput_ReturnsUpperCaseHex() {
        string result = AtomicFileStore.ComputeSha256(Bytes("abc"));

        Assert.That(result, Is.EqualTo("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD"));
    }

    [Test]
    public async Task WriteAsync_BeforeCommitThrows_KeepsTargetAndRemovesTemporaryFileAsync() {
        byte[] original = Bytes("original");
        string targetPath = Path.Combine(rootDirectory, "a.json");
        File.WriteAllBytes(targetPath, original);
        string? temporaryPathSeen = null;
        AtomicFileStore store = new(rootDirectory, null, path => {
            temporaryPathSeen = path;
            throw new IOException("simulated interruption");
        });

        IOException? exception = await Assert.ThrowsAsync<IOException>(async () => await store.WriteAsync("a.json", Bytes("new")));

        using (Assert.EnterMultipleScope()) {
            Assert.That(exception!.Message, Is.EqualTo("simulated interruption"));
            Assert.That(temporaryPathSeen, Is.Not.Null.And.EndsWith(".tmp"));
            Assert.That(File.ReadAllBytes(targetPath), Is.EqualTo(original));
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_CanceledToken_ThrowsAndKeepsTargetAsync() {
        byte[] original = Bytes("original");
        string targetPath = Path.Combine(rootDirectory, "a.json");
        File.WriteAllBytes(targetPath, original);
        AtomicFileStore store = new(rootDirectory);
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await store.WriteAsync("a.json", Bytes("new"), null, cancellation.Token)
        );

        Assert.That(File.ReadAllBytes(targetPath), Is.EqualTo(original));
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_TwentyConcurrentWrites_AllSavedAndContentIsOneOfInputsAsync() {
        AtomicFileStore store = new(rootDirectory);
        List<byte[]> inputs = Enumerable.Range(0, 20).Select(i => Bytes($"content-{i:D2}-" + new string('x', 5000))).ToList();

        AtomicWriteResult[] results = await Task.WhenAll(inputs.Select(input => store.WriteAsync("a.json", input)));

        byte[] final = File.ReadAllBytes(Path.Combine(rootDirectory, "a.json"));
        using (Assert.EnterMultipleScope()) {
            Assert.That(results.Select(result => result.Status), Is.All.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(inputs.Any(input => input.SequenceEqual(final)), Is.True);
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_TwentyConcurrentWritesWithSameOldHash_OnlyOneSavedAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteResult initial = await store.WriteAsync("a.json", Bytes("initial"));
        AtomicWriteOptions options = new() { ExpectedSha256 = initial.Sha256 };

        AtomicWriteResult[] results = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(i => store.WriteAsync("a.json", Bytes($"writer-{i}"), options))
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(results.Count(result => result.Status == AtomicWriteStatus.Saved), Is.EqualTo(1));
            Assert.That(results.Count(result => result.Status == AtomicWriteStatus.Conflict), Is.EqualTo(19));
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_ExpectedSha256Mismatch_ReturnsConflictWithoutValidatingOrWritingAsync() {
        AtomicFileStore store = new(rootDirectory);
        byte[] original = Bytes("original");
        AtomicWriteResult initial = await store.WriteAsync("a.json", original);
        int validateCalls = 0;
        AtomicWriteOptions options = new() {
            ExpectedSha256 = AtomicFileStore.ComputeSha256(Bytes("someone else")),
            Validate = _ => {
                validateCalls++;
                return true;
            }
        };

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("new"), options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Conflict));
            Assert.That(result.Sha256, Is.EqualTo(initial.Sha256));
            Assert.That(File.ReadAllBytes(Path.Combine(rootDirectory, "a.json")), Is.EqualTo(original));
            Assert.That(validateCalls, Is.Zero);
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_ExpectedSha256ButFileMissing_ReturnsConflictWithoutCreatingFileAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteOptions options = new() { ExpectedSha256 = AtomicFileStore.ComputeSha256(Bytes("anything")) };

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("new"), options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Conflict));
            Assert.That(result.Sha256, Is.Null);
            Assert.That(File.Exists(Path.Combine(rootDirectory, "a.json")), Is.False);
        }
    }

    [Test]
    public async Task WriteAsync_ValidateReturnsFalse_ReturnsValidationFailedAndKeepsMissingTargetAsync() {
        AtomicFileStore store = new(rootDirectory);
        AtomicWriteOptions options = new() { Validate = _ => false };

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("new"), options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.ValidationFailed));
            Assert.That(result.Sha256, Is.Null);
            Assert.That(File.Exists(Path.Combine(rootDirectory, "a.json")), Is.False);
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_ValidateReturnsFalse_KeepsExistingTargetAsync() {
        AtomicFileStore store = new(rootDirectory);
        byte[] original = Bytes("original");
        await store.WriteAsync("a.json", original);

        AtomicWriteResult result = await store.WriteAsync(
            "a.json",
            Bytes("new"),
            new AtomicWriteOptions { Validate = _ => false }
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.ValidationFailed));
            Assert.That(File.ReadAllBytes(Path.Combine(rootDirectory, "a.json")), Is.EqualTo(original));
        }
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_ValidateThrows_RethrowsAndKeepsTargetAsync() {
        AtomicFileStore store = new(rootDirectory);
        byte[] original = Bytes("original");
        await store.WriteAsync("a.json", original);
        AtomicWriteOptions options = new() { Validate = _ => throw new InvalidOperationException("bad validator") };

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.WriteAsync("a.json", Bytes("new"), options));

        Assert.That(File.ReadAllBytes(Path.Combine(rootDirectory, "a.json")), Is.EqualTo(original));
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_PathEscapesRoot_ThrowsArgumentExceptionAndCreatesNothingOutsideAsync() {
        AtomicFileStore store = new(rootDirectory);

        await Assert.ThrowsAsync<ArgumentException>(async () => await store.WriteAsync(Path.Combine("..", "outside.json"), Bytes("x")));

        Assert.That(File.Exists(Path.Combine(workDirectory, "outside.json")), Is.False);
    }

    [Test]
    public async Task ReadAndWrite_InvalidRelativePath_ThrowArgumentExceptionAsync() {
        AtomicFileStore store = new(rootDirectory);
        string absolutePath = Path.Combine(workDirectory, "absolute.json");

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentException>(() => store.Read(absolutePath));
            Assert.Throws<ArgumentException>(() => store.Read(" "));
            Assert.Throws<ArgumentException>(() => store.Read(""));
            Assert.Throws<ArgumentException>(() => store.Read("."));
            await Assert.ThrowsAsync<ArgumentException>(async () => await store.ReadAsync(absolutePath));
            await Assert.ThrowsAsync<ArgumentException>(async () => await store.WriteAsync(absolutePath, Bytes("x")));
            await Assert.ThrowsAsync<ArgumentException>(async () => await store.WriteAsync(" ", Bytes("x")));
            await Assert.ThrowsAsync<ArgumentException>(async () => await store.WriteAsync("", Bytes("x")));
            Assert.That(File.Exists(absolutePath), Is.False);
        }
    }

    [Test]
    public async Task WriteAsync_NullContent_ThrowsArgumentNullExceptionAsync() {
        AtomicFileStore store = new(rootDirectory);

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.WriteAsync("a.json", null!));
    }

    [Test]
    public async Task ReadAsync_FileLockedByAnotherHandle_ThrowsIOExceptionInsteadOfCorruptAsync() {
        Assume.That(OperatingSystem.IsWindows());
        AtomicFileStore store = new(rootDirectory);
        string targetPath = Path.Combine(rootDirectory, "a.json");
        File.WriteAllText(targetPath, "{}");
        using FileStream locked = new(targetPath, FileMode.Open, FileAccess.Read, FileShare.None);

        await Assert.ThrowsAsync<IOException>(async () => await store.ReadAsync("a.json"));
        Assert.Throws<IOException>(() => store.Read("a.json"));
    }

    [Test]
    public async Task WriteAsync_TargetLockedByAnotherHandle_ThrowsIOExceptionAndRemovesTemporaryFileAsync() {
        Assume.That(OperatingSystem.IsWindows());
        AtomicFileStore store = new(rootDirectory);
        string targetPath = Path.Combine(rootDirectory, "a.json");
        File.WriteAllText(targetPath, "{}");
        FileStream locked = new(targetPath, FileMode.Open, FileAccess.Read, FileShare.None);
        try {
            await Assert.ThrowsAsync<IOException>(async () => await store.WriteAsync("a.json", Bytes("new")));
        } finally {
            await locked.DisposeAsync();
        }

        Assert.That(File.ReadAllText(targetPath), Is.EqualTo("{}"));
        AssertNoTemporaryFiles();
    }

    [Test]
    public async Task WriteAsync_RootWithTrailingSeparator_AcceptsRelativePathsAsync() {
        AtomicFileStore store = new(rootDirectory + Path.DirectorySeparatorChar);

        AtomicWriteResult result = await store.WriteAsync("a.json", Bytes("x"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(AtomicWriteStatus.Saved));
            Assert.That(File.Exists(Path.Combine(rootDirectory, "a.json")), Is.True);
        }
    }

    [Test]
    public void Read_FileSystemRoot_AcceptsRelativePath() {
        string fileSystemRoot = Path.GetPathRoot(Path.GetTempPath())!;
        AtomicFileStore store = new(fileSystemRoot);

        FileReadResult result = store.Read($"desktopkit-does-not-exist-{Guid.NewGuid():N}.json");

        Assert.That(result.Exists, Is.False);
    }

    [TestCase(".")]
    [TestCase("sub/..")]
    [TestCase("a/b/../..")]
    public async Task ReadAndWrite_PathNormalizingToFileSystemRoot_ThrowsArgumentExceptionAsync(string relativePath) {
        string fileSystemRoot = Path.GetPathRoot(Path.GetTempPath())!;
        AtomicFileStore store = new(fileSystemRoot);

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentException>(() => store.Read(relativePath));
            await Assert.ThrowsAsync<ArgumentException>(async () => await store.ReadAsync(relativePath));
            await Assert.ThrowsAsync<ArgumentException>(async () => await store.WriteAsync(relativePath, Bytes("x")));
        }
    }

    [TestCase(".")]
    [TestCase("sub/..")]
    public async Task ReadAndWrite_PathNormalizingToRootDirectory_ThrowsArgumentExceptionAsync(string relativePath) {
        AtomicFileStore store = new(rootDirectory + Path.DirectorySeparatorChar);

        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentException>(() => store.Read(relativePath));
            await Assert.ThrowsAsync<ArgumentException>(async () => await store.WriteAsync(relativePath, Bytes("x")));
        }
    }

    [TestCase("C:\\", "C:\\")]
    [TestCase("C:\\data", "C:\\data\\")]
    [TestCase("C:\\data\\", "C:\\data\\")]
    public void ComputeRootPrefix_WindowsRoots_AppendsSeparatorOnlyWhenMissing(string root, string expected) {
        Assume.That(OperatingSystem.IsWindows());

        Assert.That(AtomicFileStore.ComputeRootPrefix(root), Is.EqualTo(expected));
    }

    [TestCase("/", "/")]
    [TestCase("/data", "/data/")]
    [TestCase("/data/", "/data/")]
    public void ComputeRootPrefix_UnixRoots_AppendsSeparatorOnlyWhenMissing(string root, string expected) {
        Assume.That(!OperatingSystem.IsWindows());

        Assert.That(AtomicFileStore.ComputeRootPrefix(root), Is.EqualTo(expected));
    }
    private static byte[] Bytes(string text) {
        return Encoding.UTF8.GetBytes(text);
    }

    private void AssertNoTemporaryFiles() {
        Assert.That(Directory.GetFiles(rootDirectory, "*.tmp", SearchOption.AllDirectories), Is.Empty);
    }
}
