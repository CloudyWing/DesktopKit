using System.Text;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class JsonSettingsStoreUpdateTests {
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
    public async Task UpdateAsync_FileMissing_AppliesToDefaultAndCreatesAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();
        SampleSettings? received = null;

        JsonSettingsSaveResult<SampleSettings> result = await store.UpdateAsync(settings => {
            received = settings;
            settings.Count = 4;
            return settings;
        });

        JsonSettingsLoadResult<SampleSettings> loaded = await store.LoadAsync();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(result.Attempts, Is.EqualTo(1));
            Assert.That(received!.Name, Is.EqualTo("default"));
            Assert.That(loaded.Value!.Count, Is.EqualTo(4));
        }
    }

    [Test]
    public async Task UpdateAsync_ExistingFile_AppliesToLoadedValueAsync() {
        File.WriteAllBytes(SettingsPath, Bytes("{\"Name\":\"abc\",\"Count\":3}"));
        JsonSettingsStore<SampleSettings> store = CreateStore();

        JsonSettingsSaveResult<SampleSettings> result = await store.UpdateAsync(settings => {
            settings.Count += 1;
            return settings;
        });

        JsonSettingsLoadResult<SampleSettings> loaded = await store.LoadAsync();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(result.Value!.Count, Is.EqualTo(4));
            Assert.That(loaded.Value!.Name, Is.EqualTo("abc"));
            Assert.That(loaded.Value.Count, Is.EqualTo(4));
        }
    }

    [Test]
    public async Task UpdateAsync_ConflictOnceThenSucceeds_ReloadsAndReappliesAsync() {
        WriteSettings(count: 0);
        JsonSettingsStore<SampleSettings> store = CreateStore();
        int applyCalls = 0;

        JsonSettingsSaveResult<SampleSettings> result = await store.UpdateAsync(settings => {
            applyCalls++;
            if (applyCalls == 1) {
                WriteSettings(count: 5);
            }

            settings.Count += 1;
            return settings;
        });

        JsonSettingsLoadResult<SampleSettings> loaded = await store.LoadAsync();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(result.Attempts, Is.EqualTo(2));
            Assert.That(applyCalls, Is.EqualTo(2));
            Assert.That(loaded.Value!.Count, Is.EqualTo(6));
        }
    }

    [Test]
    public async Task UpdateAsync_ConflictThenRetry_LogsDebugAsync() {
        WriteSettings(count: 0);
        ListLogger<JsonSettingsStore<SampleSettings>> logger = new();
        JsonSettingsStore<SampleSettings> store = CreateStore(null, logger);
        int applyCalls = 0;

        await store.UpdateAsync(settings => {
            applyCalls++;
            if (applyCalls == 1) {
                WriteSettings(count: 5);
            }

            return settings;
        });

        Assert.That(logger.Of(LogLevel.Debug).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 2202 }));
    }

    [Test]
    public async Task UpdateAsync_AlwaysConflict_StopsAtMaxAttemptsAsync() {
        WriteSettings(count: 0);
        JsonSettingsStore<SampleSettings> store = CreateStore(new JsonSettingsStoreOptions<SampleSettings> { MaxAttempts = 3 });
        int applyCalls = 0;

        JsonSettingsSaveResult<SampleSettings> result = await store.UpdateAsync(settings => {
            applyCalls++;
            WriteSettings(count: 1000 + applyCalls);
            return settings;
        });

        byte[] finalBytes = File.ReadAllBytes(SettingsPath);
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Conflict));
            Assert.That(result.Attempts, Is.EqualTo(3));
            Assert.That(applyCalls, Is.EqualTo(3));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(finalBytes)));
            Assert.That(Encoding.UTF8.GetString(finalBytes), Does.Contain("1003"));
        }
    }

    [Test]
    public async Task UpdateAsync_MaxAttemptsOne_DoesNotRetryAsync() {
        WriteSettings(count: 0);
        JsonSettingsStore<SampleSettings> store = CreateStore(new JsonSettingsStoreOptions<SampleSettings> { MaxAttempts = 1 });
        int applyCalls = 0;

        JsonSettingsSaveResult<SampleSettings> result = await store.UpdateAsync(settings => {
            applyCalls++;
            WriteSettings(count: 99);
            return settings;
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Conflict));
            Assert.That(result.Attempts, Is.EqualTo(1));
            Assert.That(applyCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task UpdateAsync_FileMissingThenAppears_ConflictsThenRetriesAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();
        int applyCalls = 0;

        JsonSettingsSaveResult<SampleSettings> result = await store.UpdateAsync(settings => {
            applyCalls++;
            if (applyCalls == 1) {
                WriteSettings(count: 7);
            }

            settings.Count += 1;
            return settings;
        });

        JsonSettingsLoadResult<SampleSettings> loaded = await store.LoadAsync();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(result.Attempts, Is.EqualTo(2));
            Assert.That(applyCalls, Is.EqualTo(2));
            Assert.That(loaded.Value!.Count, Is.EqualTo(8));
        }
    }

    [Test]
    public async Task UpdateAsync_ParallelIncrements_NoLostUpdateAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore(new JsonSettingsStoreOptions<SampleSettings> { MaxAttempts = 50 });

        JsonSettingsSaveResult<SampleSettings>[] results = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => store.UpdateAsync(settings => {
                settings.Count += 1;
                return settings;
            }))
        );

        JsonSettingsLoadResult<SampleSettings> loaded = await store.LoadAsync();
        using (Assert.EnterMultipleScope()) {
            Assert.That(results.Select(result => result.Status), Is.All.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(loaded.Value!.Count, Is.EqualTo(10));
        }
    }

    [Test]
    public async Task UpdateAsync_ApplyReturnsNull_ReturnsUnchangedAndWritesNothingAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();

        JsonSettingsSaveResult<SampleSettings> missing = await store.UpdateAsync(_ => null);
        bool createdWhenMissing = File.Exists(SettingsPath);
        byte[] existing = Bytes("{\"Name\":\"abc\",\"Count\":3}");
        File.WriteAllBytes(SettingsPath, existing);
        JsonSettingsSaveResult<SampleSettings> present = await store.UpdateAsync(_ => null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(missing.Status, Is.EqualTo(JsonSettingsSaveStatus.Unchanged));
            Assert.That(createdWhenMissing, Is.False);
            Assert.That(present.Status, Is.EqualTo(JsonSettingsSaveStatus.Unchanged));
            Assert.That(present.Value!.Name, Is.EqualTo("abc"));
            Assert.That(present.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(existing)));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(existing));
        }
    }

    [Test]
    public async Task UpdateAsync_CorruptFile_ReturnsUnreadableWithoutApplyingAsync() {
        byte[] corrupt = Bytes("{ not json");
        File.WriteAllBytes(SettingsPath, corrupt);
        JsonSettingsStore<SampleSettings> store = CreateStore();
        int applyCalls = 0;

        JsonSettingsSaveResult<SampleSettings> result = await store.UpdateAsync(settings => {
            applyCalls++;
            return settings;
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Unreadable));
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(applyCalls, Is.Zero);
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(corrupt));
        }
    }

    [Test]
    public async Task UpdateAsync_ApplyThrows_PropagatesAndWritesNothingAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await store.UpdateAsync(_ => throw new InvalidOperationException("bad apply"))
        );

        Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
    }

    [Test]
    public async Task UpdateAsync_ValidateFalse_ReturnsValidationFailedWithoutRetryAsync() {
        WriteSettings(count: 1);
        byte[] before = File.ReadAllBytes(SettingsPath);
        JsonSettingsStore<SampleSettings> store = CreateStore(new JsonSettingsStoreOptions<SampleSettings> {
            Validate = settings => settings.Count < 10
        });
        int applyCalls = 0;

        JsonSettingsSaveResult<SampleSettings> result = await store.UpdateAsync(settings => {
            applyCalls++;
            settings.Count = 99;
            return settings;
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.ValidationFailed));
            Assert.That(result.Attempts, Is.EqualTo(1));
            Assert.That(applyCalls, Is.EqualTo(1));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(before));
        }
    }

    [Test]
    public async Task UpdateAsync_NullApply_ThrowsArgumentNullExceptionAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await store.UpdateAsync(null!));
    }

    [Test]
    public async Task UpdateAsync_CanceledToken_ThrowsOperationCanceledExceptionAsync() {
        JsonSettingsStore<SampleSettings> store = CreateStore();
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await store.UpdateAsync(settings => settings, cancellation.Token));
        Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
    }

    private string SettingsPath => Path.Combine(rootDirectory, "settings.json");

    private JsonSettingsStore<SampleSettings> CreateStore(
        JsonSettingsStoreOptions<SampleSettings>? options = null,
        ILogger<JsonSettingsStore<SampleSettings>>? logger = null
    ) {
        return new JsonSettingsStore<SampleSettings>(fileStore, "settings.json", () => new SampleSettings(), options, logger);
    }

    private void WriteSettings(int count) {
        File.WriteAllBytes(SettingsPath, Bytes($"{{\"Name\":\"external\",\"Count\":{count}}}"));
    }

    private static byte[] Bytes(string text) {
        return Encoding.UTF8.GetBytes(text);
    }

    public sealed class SampleSettings {
        public string Name { get; set; } = "default";

        public int Count { get; set; }
    }
}
