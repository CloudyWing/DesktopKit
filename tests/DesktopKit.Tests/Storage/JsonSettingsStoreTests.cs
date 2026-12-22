using System.Text;
using System.Text.Json;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class JsonSettingsStoreTests {
    private string workDirectory = null!;
    private string rootDirectory = null!;
    private AtomicFileStore fileStore = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        rootDirectory = Path.Combine(workDirectory, "root");
        Directory.CreateDirectory(rootDirectory);
        fileStore = new AtomicFileStore(rootDirectory);
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public async Task LoadAsync_FileMissing_ReturnsNotFoundWithDefaultAndCreatesNothingAsync() {
        int createCalls = 0;
        JsonSettingsStore<SampleSettings> store = new(fileStore, "settings.json", () => {
            createCalls++;
            return new SampleSettings { Name = "default-name" };
        });

        JsonSettingsLoadResult<SampleSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.NotFound));
            Assert.That(result.Value!.Name, Is.EqualTo("default-name"));
            Assert.That(result.Sha256, Is.Null);
            Assert.That(result.FileVersion, Is.Null);
            Assert.That(createCalls, Is.EqualTo(1));
            Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
        }
    }

    [Test]
    public async Task LoadAsync_ValidFile_ReturnsLoadedAsync() {
        byte[] content = Bytes("{\"Name\":\"abc\",\"Count\":3}");
        File.WriteAllBytes(SettingsPath, content);
        JsonSettingsStore<SampleSettings> store = CreateStore();

        JsonSettingsLoadResult<SampleSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(result.Value!.Name, Is.EqualTo("abc"));
            Assert.That(result.Value.Count, Is.EqualTo(3));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(content)));
            Assert.That(result.Error, Is.Null);
        }
    }

    [Test]
    public async Task LoadAsync_FileWithUtf8Bom_LoadsAsync() {
        byte[] content = [.. new byte[] { 0xEF, 0xBB, 0xBF }, .. Bytes("{\"Name\":\"bom\",\"Count\":1}")];
        File.WriteAllBytes(SettingsPath, content);
        JsonSettingsStore<SampleSettings> store = CreateStore();

        JsonSettingsLoadResult<SampleSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(result.Value!.Name, Is.EqualTo("bom"));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(content)));
        }
    }

    [Test]
    public async Task LoadAsync_CustomSerializerOptions_AreUsedAsync() {
        File.WriteAllBytes(SettingsPath, Bytes("{\"name\":\"x\",\"count\":9}"));
        JsonSettingsStoreOptions<SampleSettings> options = new() {
            SerializerOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }
        };
        JsonSettingsStore<SampleSettings> store = CreateStore(options);

        JsonSettingsLoadResult<SampleSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(result.Value!.Name, Is.EqualTo("x"));
            Assert.That(result.Value.Count, Is.EqualTo(9));
        }
    }

    [TestCase("{ not json", false)]
    [TestCase("", false)]
    [TestCase("null", false)]
    [TestCase("{\"Name\":\"valid\",\"Count\":1}", true)]
    public async Task LoadAsync_InvalidJson_ReturnsCorruptAndLeavesDirectoryUntouchedAsync(string text, bool validateReturnsFalse) {
        byte[] content = Bytes(text);
        File.WriteAllBytes(SettingsPath, content);
        JsonSettingsStoreOptions<SampleSettings> options = new() {
            Validate = validateReturnsFalse ? _ => false : null
        };
        JsonSettingsStore<SampleSettings> store = CreateStore(options);

        JsonSettingsLoadResult<SampleSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Corrupt));
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(content)));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(content));
            Assert.That(Directory.GetFileSystemEntries(rootDirectory).Select(Path.GetFileName), Is.EqualTo(new[] { "settings.json" }));
        }
    }

    [Test]
    public async Task LoadAsync_ValidateFalse_ReportsInvalidDataExceptionAsync() {
        File.WriteAllBytes(SettingsPath, Bytes("{\"Name\":\"valid\",\"Count\":1}"));
        JsonSettingsStore<SampleSettings> store = CreateStore(new JsonSettingsStoreOptions<SampleSettings> { Validate = _ => false });

        JsonSettingsLoadResult<SampleSettings> result = await store.LoadAsync();

        Assert.That(result.Error, Is.InstanceOf<InvalidDataException>());
    }

    [Test]
    public async Task LoadAsync_Corrupt_LogsWarningWithExceptionAsync() {
        File.WriteAllBytes(SettingsPath, Bytes("{ not json"));
        ListLogger<JsonSettingsStore<SampleSettings>> logger = new();
        JsonSettingsStore<SampleSettings> store = CreateStore(null, logger);

        await store.LoadAsync();

        ListLogger<JsonSettingsStore<SampleSettings>>.LogEntry entry = logger.Of(LogLevel.Warning).Single();
        using (Assert.EnterMultipleScope()) {
            Assert.That(entry.EventId.Id, Is.EqualTo(2201));
            Assert.That(entry.Exception, Is.Not.Null);
        }
    }

    [Test]
    public async Task SaveAsync_NullExpectedAndFileMissing_CreatesFileAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();

        JsonSettingsSaveResult<SampleSettings> result = await store.SaveAsync(new SampleSettings { Name = "n", Count = 2 }, null);

        byte[] written = File.ReadAllBytes(SettingsPath);
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(result.Attempts, Is.EqualTo(1));
            Assert.That(Encoding.UTF8.GetString(written), Does.Contain(Environment.NewLine).Or.Contain("\n"));
            Assert.That(written[0], Is.Not.EqualTo(0xEF));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(written)));
        }
    }

    [Test]
    public async Task SaveAsync_MatchingHash_SavesAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();
        JsonSettingsSaveResult<SampleSettings> first = await store.SaveAsync(new SampleSettings { Count = 1 }, null);

        JsonSettingsSaveResult<SampleSettings> second = await store.SaveAsync(new SampleSettings { Count = 2 }, first.Sha256);

        JsonSettingsLoadResult<SampleSettings> loaded = await store.LoadAsync();
        using (Assert.EnterMultipleScope()) {
            Assert.That(second.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(loaded.Value!.Count, Is.EqualTo(2));
            Assert.That(second.Sha256, Is.EqualTo(loaded.Sha256));
        }
    }

    [Test]
    public async Task SaveAsync_AfterCorruptLoadWithItsHash_OverwritesAsync() {
        File.WriteAllBytes(SettingsPath, Bytes("{ not json"));
        JsonSettingsStore<SampleSettings> store = CreateStore();
        JsonSettingsLoadResult<SampleSettings> corrupt = await store.LoadAsync();

        JsonSettingsSaveResult<SampleSettings> result = await store.SaveAsync(new SampleSettings { Name = "fixed" }, corrupt.Sha256);

        JsonSettingsLoadResult<SampleSettings> loaded = await store.LoadAsync();
        using (Assert.EnterMultipleScope()) {
            Assert.That(corrupt.Status, Is.EqualTo(JsonSettingsLoadStatus.Corrupt));
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(loaded.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(loaded.Value!.Name, Is.EqualTo("fixed"));
        }
    }

    [Test]
    public async Task SaveAsync_BackupConfigured_KeepsPreviousVersionAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore(new JsonSettingsStoreOptions<SampleSettings> {
            BackupRelativePath = "settings.bak"
        });
        string backupPath = Path.Combine(rootDirectory, "settings.bak");

        JsonSettingsSaveResult<SampleSettings> created = await store.SaveAsync(new SampleSettings { Count = 1 }, null);
        bool backupAfterCreate = File.Exists(backupPath);
        byte[] firstBytes = File.ReadAllBytes(SettingsPath);
        JsonSettingsSaveResult<SampleSettings> overwritten = await store.SaveAsync(new SampleSettings { Count = 2 }, created.Sha256);

        using (Assert.EnterMultipleScope()) {
            Assert.That(created.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(backupAfterCreate, Is.False);
            Assert.That(overwritten.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(File.ReadAllBytes(backupPath), Is.EqualTo(firstBytes));
        }
    }

    [Test]
    public async Task SaveAsync_NullExpectedAndFileExists_ReturnsConflictAndKeepsFileAsync() {
        byte[] existing = Bytes("{\"Name\":\"existing\",\"Count\":1}");
        File.WriteAllBytes(SettingsPath, existing);
        JsonSettingsStore<SampleSettings> store = CreateStore();

        JsonSettingsSaveResult<SampleSettings> result = await store.SaveAsync(new SampleSettings { Name = "mine" }, null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Conflict));
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(existing)));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(existing));
        }
    }

    [Test]
    public async Task SaveAsync_StaleHash_ReturnsConflictAsync() {
        byte[] existing = Bytes("{\"Name\":\"existing\",\"Count\":1}");
        File.WriteAllBytes(SettingsPath, existing);
        JsonSettingsStore<SampleSettings> store = CreateStore();

        JsonSettingsSaveResult<SampleSettings> result = await store.SaveAsync(
            new SampleSettings { Name = "mine" },
            AtomicFileStore.ComputeSha256(Bytes("stale"))
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Conflict));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(existing)));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(existing));
        }
    }

    [Test]
    public async Task SaveAsync_AfterNotFoundLoadAndFileAppears_ReturnsConflictAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();
        JsonSettingsLoadResult<SampleSettings> notFound = await store.LoadAsync();
        byte[] external = Bytes("{\"Name\":\"external\",\"Count\":5}");
        File.WriteAllBytes(SettingsPath, external);

        JsonSettingsSaveResult<SampleSettings> result = await store.SaveAsync(notFound.Value!, notFound.Sha256);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Conflict));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(external));
        }
    }

    [Test]
    public async Task SaveAsync_ValidateFalse_ReturnsValidationFailedAndDoesNotWriteAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore(new JsonSettingsStoreOptions<SampleSettings> {
            Validate = settings => settings.Count >= 0
        });

        JsonSettingsSaveResult<SampleSettings> result = await store.SaveAsync(new SampleSettings { Count = -1 }, null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.ValidationFailed));
            Assert.That(result.Attempts, Is.EqualTo(1));
            Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
        }
    }

    [Test]
    public async Task SaveAsync_NullValue_ThrowsArgumentNullExceptionAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.SaveAsync(null!, null));
    }

    [Test]
    public void Constructor_PathOutsideRoot_ThrowsArgumentException() {
        Assert.Throws<ArgumentException>(
            () => new JsonSettingsStore<SampleSettings>(fileStore, Path.Combine("..", "outside.json"), () => new SampleSettings())
        );
        Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
    }

    [Test]
    public void Constructor_BackupEqualsPath_ThrowsArgumentException() {
        JsonSettingsStoreOptions<SampleSettings> options = new() { BackupRelativePath = "./settings.json" };

        Assert.Throws<ArgumentException>(() => CreateStore(options));
        Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
    }

    [Test]
    public void Constructor_BackupOutsideRoot_ThrowsArgumentException() {
        JsonSettingsStoreOptions<SampleSettings> options = new() { BackupRelativePath = Path.Combine("..", "settings.bak") };

        Assert.Throws<ArgumentException>(() => CreateStore(options));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_MaxAttemptsLessThanOne_ThrowsArgumentOutOfRangeException(int maxAttempts) {
        JsonSettingsStoreOptions<SampleSettings> options = new() { MaxAttempts = maxAttempts };

        Assert.Throws<ArgumentOutOfRangeException>(() => CreateStore(options));
    }

    [Test]
    public void Constructor_NullCreateDefault_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(
            () => new JsonSettingsStore<SampleSettings>(fileStore, "settings.json", null!)
        );
        Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
    }

    [Test]
    public void Constructor_NullStoreOrSerializerOptions_ThrowsArgumentNullException() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(
                () => new JsonSettingsStore<SampleSettings>(null!, "settings.json", () => new SampleSettings())
            );
            Assert.Throws<ArgumentNullException>(
                () => CreateStore(new JsonSettingsStoreOptions<SampleSettings> { SerializerOptions = null! })
            );
        }
    }

    [Test]
    public async Task Constructor_OptionsModifiedAfterwards_DoesNotAffectStoreAsync() {
        File.WriteAllBytes(SettingsPath, Bytes("{\"Name\":\"abc\",\"Count\":3}"));
        JsonSettingsStoreOptions<SampleSettings> options = new();
        JsonSettingsStore<SampleSettings> store = CreateStore(options);
        options.Validate = _ => false;
        options.MaxAttempts = 0;

        JsonSettingsLoadResult<SampleSettings> result = await store.LoadAsync();

        Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
    }

    [Test]
    public async Task LoadAsync_FileLockedByAnotherHandle_ThrowsIOExceptionInsteadOfCorruptAsync() {
        Assume.That(OperatingSystem.IsWindows());
        File.WriteAllBytes(SettingsPath, Bytes("{}"));
        JsonSettingsStore<SampleSettings> store = CreateStore();
        using FileStream locked = new(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None);

        await Assert.ThrowsAsync<IOException>(async () => await store.LoadAsync());
    }

    [Test]
    public async Task LoadAsync_CanceledToken_ThrowsOperationCanceledExceptionAsync() {
        File.WriteAllBytes(SettingsPath, Bytes("{ not json"));
        JsonSettingsStore<SampleSettings> store = CreateStore();
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await store.LoadAsync(cancellation.Token));
    }

    [Test]
    public async Task SaveAsync_CanceledToken_ThrowsOperationCanceledExceptionAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(
            async () => await store.SaveAsync(new SampleSettings(), null, cancellation.Token)
        );
        Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
    }

    private string SettingsPath => Path.Combine(rootDirectory, "settings.json");

    private JsonSettingsStore<SampleSettings> CreateStore(
        JsonSettingsStoreOptions<SampleSettings>? options = null,
        ILogger<JsonSettingsStore<SampleSettings>>? logger = null
    ) {
        return new JsonSettingsStore<SampleSettings>(fileStore, "settings.json", () => new SampleSettings(), options, logger);
    }

    private static byte[] Bytes(string text) {
        return Encoding.UTF8.GetBytes(text);
    }

    public sealed class SampleSettings {
        public string Name { get; set; } = "default";

        public int Count { get; set; }
    }
}
