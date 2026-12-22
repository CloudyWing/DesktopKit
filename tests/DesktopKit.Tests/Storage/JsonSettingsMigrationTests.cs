using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class JsonSettingsMigrationTests {
    private string workDirectory = null!;
    private string rootDirectory = null!;
    private AtomicFileStore fileStore = null!;
    private List<string> calls = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        rootDirectory = Path.Combine(workDirectory, "root");
        Directory.CreateDirectory(rootDirectory);
        fileStore = new AtomicFileStore(rootDirectory);
        calls = [];
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public async Task LoadAsync_OldVersion_MigratesInOrderAndWritesBackAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":1,\"name\":\"Old\"}");
        JsonSettingsStore<VersionedSettings> store = CreateStore();

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();
        JsonSettingsLoadResult<VersionedSettings> second = await store.LoadAsync();

        JsonObject disk = ReadDisk();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Migrated));
            Assert.That(result.FileVersion, Is.EqualTo(1));
            Assert.That(calls, Is.EqualTo(new[] { "1->2", "2->3" }));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("Old"));
            Assert.That(result.Value.Theme, Is.EqualTo("light"));
            Assert.That((int?)disk["schemaVersion"], Is.EqualTo(3));
            Assert.That(disk.ContainsKey("name"), Is.False);
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(File.ReadAllBytes(SettingsPath))));
            Assert.That(second.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(second.FileVersion, Is.EqualTo(3));
        }
    }

    [Test]
    public async Task LoadAsync_VersionTwoFile_RunsOnlyLastStepAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":2,\"displayName\":\"Two\"}");
        JsonSettingsStore<VersionedSettings> store = CreateStore();

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Migrated));
            Assert.That(calls, Is.EqualTo(new[] { "2->3" }));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("Two"));
        }
    }

    [Test]
    public async Task LoadAsync_CurrentVersionFile_LoadsWithoutMigrationAndKeepsBytesAsync() {
        byte[] content = Bytes("{\"schemaVersion\":3,\"displayName\":\"Now\",\"theme\":\"dark\"}");
        File.WriteAllBytes(SettingsPath, content);
        JsonSettingsStore<VersionedSettings> store = CreateStore();

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(result.FileVersion, Is.EqualTo(3));
            Assert.That(result.Value!.Theme, Is.EqualTo("dark"));
            Assert.That(calls, Is.Empty);
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(content));
        }
    }

    [Test]
    public async Task LoadAsync_SkippingStep_UsedAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":1,\"name\":\"Jump\"}");
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(3).AddStep(1, 3, root => {
            calls.Add("1->3");
            JsonNode? name = root["name"];
            root.Remove("name");
            root["displayName"] = name;
        });
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Migrated));
            Assert.That(calls, Is.EqualTo(new[] { "1->3" }));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("Jump"));
            Assert.That((int?)ReadDisk()["schemaVersion"], Is.EqualTo(3));
        }
    }

    [Test]
    public async Task LoadAsync_MissingVersionWithMissingVersionAs_MigratesFromThatVersionAsync() {
        File.WriteAllText(SettingsPath, "{\"name\":\"Legacy\"}");
        JsonSettingsVersioning versioning = CreateVersioning();
        versioning.MissingVersionAs = 1;
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Migrated));
            Assert.That(result.FileVersion, Is.EqualTo(1));
            Assert.That(calls, Is.EqualTo(new[] { "1->2", "2->3" }));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("Legacy"));
        }
    }

    [Test]
    public async Task LoadAsync_CustomNestedVersionPath_ReadsAndWritesNestedPropertyAsync() {
        File.WriteAllText(SettingsPath, "{\"meta\":{\"version\":1},\"name\":\"Nested\"}");
        JsonSettingsVersioning versioning = CreateVersioning();
        versioning.VersionPath = ["meta", "version"];
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        JsonSettingsLoadResult<VersionedSettings> migrated = await store.LoadAsync();
        JsonObject afterMigration = ReadDisk();
        JsonSettingsSaveResult<VersionedSettings> saved = await store.SaveAsync(
            new VersionedSettings { DisplayName = "Saved" },
            migrated.Sha256
        );
        JsonObject afterSave = ReadDisk();

        using (Assert.EnterMultipleScope()) {
            Assert.That(migrated.Status, Is.EqualTo(JsonSettingsLoadStatus.Migrated));
            Assert.That((int?)afterMigration["meta"]!["version"], Is.EqualTo(3));
            Assert.That(afterMigration.ContainsKey("schemaVersion"), Is.False);
            Assert.That(saved.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That((int?)afterSave["meta"]!["version"], Is.EqualTo(3));
            Assert.That((string?)afterSave["displayName"], Is.EqualTo("Saved"));
        }
    }

    [Test]
    public async Task LoadAsync_MissingIntermediateVersionPathWithCaseInsensitiveOptions_CreatesNestedVersionAsync() {
        File.WriteAllText(SettingsPath, "{\"name\":\"Legacy\"}");
        JsonSettingsVersioning versioning = CreateVersioning();
        versioning.MissingVersionAs = 1;
        versioning.VersionPath = ["Meta", "Inner", "Version"];
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => {
            options.Versioning = versioning;
            options.SerializerOptions.PropertyNameCaseInsensitive = true;
        });

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();
        JsonObject disk = ReadDisk();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Migrated));
            Assert.That(disk.Count(property => string.Equals(property.Key, "meta", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(1));
            Assert.That((int?)disk["Meta"]!["Inner"]!["Version"], Is.EqualTo(3));
        }
    }

    [Test]
    public async Task LoadAsync_TrailingCommaAllowedBySerializerOptions_LoadsAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":3,\"displayName\":\"Comma\",}");
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.SerializerOptions.AllowTrailingCommas = true);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("Comma"));
        }
    }

    [Test]
    public async Task LoadAsync_FileWithUtf8Bom_MigratesAsync() {
        File.WriteAllBytes(SettingsPath, [.. new byte[] { 0xEF, 0xBB, 0xBF }, .. Bytes("{\"schemaVersion\":2,\"displayName\":\"Bom\"}")]);
        JsonSettingsStore<VersionedSettings> store = CreateStore();

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Migrated));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("Bom"));
        }
    }

    [Test]
    public async Task SaveAsync_Versioned_WritesCurrentVersionWithoutVersionPropertyOnTypeAsync() {
        JsonSettingsStore<VersionedSettings> store = CreateStore();

        JsonSettingsSaveResult<VersionedSettings> saved = await store.SaveAsync(new VersionedSettings { DisplayName = "Fresh" }, null);
        JsonSettingsLoadResult<VersionedSettings> loaded = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(saved.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That((int?)ReadDisk()["schemaVersion"], Is.EqualTo(3));
            Assert.That(loaded.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(loaded.Value!.DisplayName, Is.EqualTo("Fresh"));
            Assert.That(calls, Is.Empty);
        }
    }

    [Test]
    public async Task SaveAsync_TypeWithStaleVersionProperty_FileKeepsCurrentVersionAsync() {
        JsonSettingsStore<SelfVersionedSettings> store = new(
            fileStore,
            "settings.json",
            () => new SelfVersionedSettings(),
            new JsonSettingsStoreOptions<SelfVersionedSettings> {
                SerializerOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase },
                Versioning = new JsonSettingsVersioning(3)
            }
        );

        await store.SaveAsync(new SelfVersionedSettings { SchemaVersion = 1, Name = "Stale" }, null);
        JsonSettingsLoadResult<SelfVersionedSettings> loaded = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That((int?)ReadDisk()["schemaVersion"], Is.EqualTo(3));
            Assert.That(loaded.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(loaded.Value!.Name, Is.EqualTo("Stale"));
        }
    }

    [Test]
    public async Task SaveAsync_ValueSerializesToNonObject_ThrowsInvalidOperationExceptionAsync() {
        JsonSettingsStore<List<string>> store = new(
            fileStore,
            "list.json",
            () => [],
            new JsonSettingsStoreOptions<List<string>> { Versioning = new JsonSettingsVersioning(1) }
        );

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.SaveAsync(["a"], null));
    }

    [Test]
    public async Task LoadAsync_WriteBackConflict_RereadsAndReturnsLoadedAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":1,\"name\":\"Old\"}");
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(2).AddStep(1, 2, _ => {
            calls.Add("1->2");
            File.WriteAllText(SettingsPath, "{\"schemaVersion\":2,\"displayName\":\"Other process\"}");
        });
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("Other process"));
            Assert.That(calls, Is.EqualTo(new[] { "1->2" }));
        }
    }

    [Test]
    public async Task LoadAsync_WriteBackAlwaysConflicts_ReturnsConflictAfterMaxAttemptsAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":1,\"name\":\"start\"}");
        int stepCalls = 0;
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(2).AddStep(1, 2, _ => {
            stepCalls++;
            File.WriteAllText(SettingsPath, $"{{\"schemaVersion\":1,\"name\":\"external-{stepCalls}\"}}");
        });
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => {
            options.Versioning = versioning;
            options.MaxAttempts = 3;
        });

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        byte[] finalBytes = File.ReadAllBytes(SettingsPath);
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Conflict));
            Assert.That(result.Value, Is.Null);
            Assert.That(stepCalls, Is.EqualTo(3));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(finalBytes)));
            Assert.That(Encoding.UTF8.GetString(finalBytes), Does.Contain("external-3"));
        }
    }

    [Test]
    public async Task LoadAsync_MigrationWithBackup_KeepsPreMigrationFileAsync() {
        byte[] original = Bytes("{\"schemaVersion\":1,\"name\":\"Before\"}");
        File.WriteAllBytes(SettingsPath, original);
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.BackupRelativePath = "settings.bak");

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Migrated));
            Assert.That(File.ReadAllBytes(Path.Combine(rootDirectory, "settings.bak")), Is.EqualTo(original));
        }
    }

    [Test]
    public async Task LoadAsync_MigratedLog_WritesInformationAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":2,\"displayName\":\"x\"}");
        ListLogger<JsonSettingsStore<VersionedSettings>> logger = new();
        JsonSettingsStore<VersionedSettings> store = CreateStore(null, logger);

        await store.LoadAsync();

        Assert.That(logger.Of(LogLevel.Information).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 2205 }));
    }

    [Test]
    public async Task UpdateAsync_OldVersionFile_MigratesThenAppliesAndSavesAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":2,\"displayName\":\"Two\"}");
        JsonSettingsStore<VersionedSettings> store = CreateStore();

        JsonSettingsSaveResult<VersionedSettings> result = await store.UpdateAsync(settings => {
            settings.Count = 5;
            return settings;
        });

        JsonObject disk = ReadDisk();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(result.Attempts, Is.EqualTo(1));
            Assert.That(calls, Is.EqualTo(new[] { "2->3" }));
            Assert.That((int?)disk["schemaVersion"], Is.EqualTo(3));
            Assert.That((int?)disk["count"], Is.EqualTo(5));
            Assert.That((string?)disk["theme"], Is.EqualTo("light"));
        }
    }

    [Test]
    public async Task LoadAsync_TwoParallelLoadsOfOldFile_ExactlyOneMigratesAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":1,\"name\":\"Old\"}");
        JsonSettingsStore<VersionedSettings> store = CreateStore();

        JsonSettingsLoadResult<VersionedSettings>[] results = await Task.WhenAll(store.LoadAsync(), store.LoadAsync());

        using (Assert.EnterMultipleScope()) {
            Assert.That(results.Count(result => result.Status == JsonSettingsLoadStatus.Migrated), Is.EqualTo(1));
            Assert.That(results.Count(result => result.Status == JsonSettingsLoadStatus.Loaded), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task LoadAsync_StepThrows_ReturnsMigrationFailedAndKeepsFileAsync() {
        byte[] original = Bytes("{\"schemaVersion\":1,\"name\":\"Old\"}");
        File.WriteAllBytes(SettingsPath, original);
        InvalidOperationException failure = new("boom");
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(3)
            .AddStep(1, 2, _ => throw failure)
            .AddStep(2, 3, _ => calls.Add("2->3"));
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.MigrationFailed));
            Assert.That(result.Error, Is.SameAs(failure));
            Assert.That(result.Value, Is.Null);
            Assert.That(result.FileVersion, Is.EqualTo(1));
            Assert.That(calls, Is.Empty);
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(original)));
            AssertDirectoryUntouched(original);
        }
    }

    [Test]
    public async Task LoadAsync_MigrationGap_ReturnsMigrationFailedAsync() {
        byte[] original = Bytes("{\"schemaVersion\":1,\"name\":\"Old\"}");
        File.WriteAllBytes(SettingsPath, original);
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(3).AddStep(2, 3, _ => calls.Add("2->3"));
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.MigrationFailed));
            Assert.That(result.Error, Is.TypeOf<InvalidOperationException>());
            Assert.That(calls, Is.Empty);
            AssertDirectoryUntouched(original);
        }
    }

    [Test]
    public async Task LoadAsync_MigratedValueCannotDeserialize_ReturnsMigrationFailedAsync() {
        byte[] original = Bytes("{\"schemaVersion\":2,\"displayName\":\"x\"}");
        File.WriteAllBytes(SettingsPath, original);
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(3).AddStep(2, 3, root => root["count"] = "not a number");
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.MigrationFailed));
            Assert.That(result.Error, Is.Not.Null);
            AssertDirectoryUntouched(original);
        }
    }

    [Test]
    public async Task LoadAsync_MigratedValueFailsValidate_ReturnsMigrationFailedAsync() {
        byte[] original = Bytes("{\"schemaVersion\":2,\"displayName\":\"x\"}");
        File.WriteAllBytes(SettingsPath, original);
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Validate = settings => settings.Theme != "light");

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.MigrationFailed));
            Assert.That(result.Error, Is.InstanceOf<InvalidDataException>());
            AssertDirectoryUntouched(original);
        }
    }

    [Test]
    public async Task LoadAsync_MigrationFailed_LogsWarningWithExceptionAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":1,\"name\":\"Old\"}");
        ListLogger<JsonSettingsStore<VersionedSettings>> logger = new();
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(2).AddStep(1, 2, _ => throw new InvalidOperationException("boom"));
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning, logger);

        await store.LoadAsync();

        ListLogger<JsonSettingsStore<VersionedSettings>>.LogEntry entry = logger.Of(LogLevel.Warning).Single();
        using (Assert.EnterMultipleScope()) {
            Assert.That(entry.EventId.Id, Is.EqualTo(2203));
            Assert.That(entry.Exception, Is.Not.Null);
        }
    }

    [Test]
    public async Task LoadAsync_StepThrowsOperationCanceled_PropagatesAndKeepsFileAsync() {
        byte[] original = Bytes("{\"schemaVersion\":1,\"name\":\"Old\"}");
        File.WriteAllBytes(SettingsPath, original);
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(2).AddStep(1, 2, _ => throw new OperationCanceledException());
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        await Assert.CatchAsync<OperationCanceledException>(async () => await store.LoadAsync());

        AssertDirectoryUntouched(original);
    }

    [Test]
    public async Task LoadAsync_FileNewerThanCurrent_ReturnsUnsupportedVersionAndKeepsFileAsync() {
        byte[] original = Bytes("{\"schemaVersion\":4,\"displayName\":\"Future\"}");
        File.WriteAllBytes(SettingsPath, original);
        ListLogger<JsonSettingsStore<VersionedSettings>> logger = new();
        JsonSettingsStore<VersionedSettings> store = CreateStore(null, logger);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.UnsupportedVersion));
            Assert.That(result.FileVersion, Is.EqualTo(4));
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error, Is.TypeOf<NotSupportedException>());
            Assert.That(calls, Is.Empty);
            Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 2204 }));
            AssertDirectoryUntouched(original);
        }
    }

    [TestCase("unsupported")]
    [TestCase("migrationFailed")]
    [TestCase("corrupt")]
    public async Task UpdateAsync_UnreadableFile_ReturnsUnreadableWithoutApplyingAsync(string scenario) {
        byte[] original = scenario switch {
            "unsupported" => Bytes("{\"schemaVersion\":9,\"displayName\":\"Future\"}"),
            "migrationFailed" => Bytes("{\"schemaVersion\":1,\"name\":\"Old\"}"),
            _ => Bytes("{ not json")
        };
        File.WriteAllBytes(SettingsPath, original);
        JsonSettingsVersioning versioning = new JsonSettingsVersioning(3).AddStep(1, 2, _ => throw new InvalidOperationException("boom"));
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);
        int applyCalls = 0;

        JsonSettingsSaveResult<VersionedSettings> result = await store.UpdateAsync(settings => {
            applyCalls++;
            return settings;
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Unreadable));
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(applyCalls, Is.Zero);
            AssertDirectoryUntouched(original);
        }
    }

    [TestCase("{\"displayName\":\"x\"}")]
    [TestCase("{\"schemaVersion\":\"1\"}")]
    [TestCase("{\"schemaVersion\":1.5}")]
    [TestCase("{\"schemaVersion\":-1}")]
    [TestCase("{\"schemaVersion\":true}")]
    [TestCase("[1,2]")]
    [TestCase("{\"schemaVersion\":null}")]
    public async Task LoadAsync_InvalidVersionField_ReturnsCorruptAsync(string text) {
        byte[] original = Bytes(text);
        File.WriteAllBytes(SettingsPath, original);
        JsonSettingsStore<VersionedSettings> store = CreateStore();

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Corrupt));
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error, Is.Not.Null);
            Assert.That(calls, Is.Empty);
            AssertDirectoryUntouched(original);
        }
    }

    [Test]
    public async Task LoadAsync_CurrentVersionFileCannotDeserialize_ReturnsCorruptWithFileVersionAsync() {
        byte[] original = Bytes("{\"schemaVersion\":3,\"count\":\"oops\"}");
        File.WriteAllBytes(SettingsPath, original);
        JsonSettingsStore<VersionedSettings> store = CreateStore();

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Corrupt));
            Assert.That(result.FileVersion, Is.EqualTo(3));
            AssertDirectoryUntouched(original);
        }
    }

    private string SettingsPath => Path.Combine(rootDirectory, "settings.json");

    private JsonSettingsVersioning CreateVersioning() {
        return new JsonSettingsVersioning(3)
            .AddStep(1, 2, root => {
                calls.Add("1->2");
                JsonNode? name = root["name"];
                root.Remove("name");
                root["displayName"] = name;
            })
            .AddStep(2, 3, root => {
                calls.Add("2->3");
                root["theme"] = "light";
            });
    }

    private JsonSettingsStore<VersionedSettings> CreateStore(
        Action<JsonSettingsStoreOptions<VersionedSettings>>? configure = null,
        ILogger<JsonSettingsStore<VersionedSettings>>? logger = null
    ) {
        JsonSettingsStoreOptions<VersionedSettings> options = new() {
            SerializerOptions = new JsonSerializerOptions {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            },
            Versioning = CreateVersioning()
        };
        configure?.Invoke(options);
        return new JsonSettingsStore<VersionedSettings>(fileStore, "settings.json", () => new VersionedSettings(), options, logger);
    }

    private JsonObject ReadDisk() {
        return JsonNode.Parse(File.ReadAllBytes(SettingsPath))!.AsObject();
    }

    private void AssertDirectoryUntouched(byte[] expectedContent) {
        using (Assert.EnterMultipleScope()) {
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(expectedContent));
            Assert.That(Directory.GetFileSystemEntries(rootDirectory).Select(Path.GetFileName), Is.EqualTo(new[] { "settings.json" }));
        }
    }

    private static byte[] Bytes(string text) {
        return Encoding.UTF8.GetBytes(text);
    }

    public sealed class VersionedSettings {
        public string DisplayName { get; set; } = "default";

        public string Theme { get; set; } = "dark";

        public int Count { get; set; }
    }

    public sealed class SelfVersionedSettings {
        public int SchemaVersion { get; set; } = 1;

        public string Name { get; set; } = "default";
    }

    [TestCase("{\"schemaVersion\":null,\"name\":\"x\"}", "schemaVersion")]
    [TestCase("{\"meta\":null,\"name\":\"x\"}", "meta.version")]
    [TestCase("{\"meta\":{\"version\":null},\"name\":\"x\"}", "meta.version")]
    public async Task LoadAsync_ExplicitNullVersionWithMissingVersionAs_ReturnsCorruptAndKeepsFileAsync(string text, string path) {
        byte[] original = Bytes(text);
        File.WriteAllBytes(SettingsPath, original);
        JsonSettingsVersioning versioning = CreateVersioning();
        versioning.MissingVersionAs = 1;
        versioning.VersionPath = [.. path.Split('.')];
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Corrupt));
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error, Is.InstanceOf<InvalidDataException>());
            Assert.That(calls, Is.Empty);
            AssertDirectoryUntouched(original);
        }
    }

    [Test]
    public async Task LoadAsync_AbsentVersionPropertyWithMissingVersionAs_StillMigratesAsync() {
        File.WriteAllText(SettingsPath, "{\"meta\":{},\"name\":\"Legacy\"}");
        JsonSettingsVersioning versioning = CreateVersioning();
        versioning.MissingVersionAs = 1;
        versioning.VersionPath = ["meta", "version"];
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.Versioning = versioning);

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Migrated));
            Assert.That(result.FileVersion, Is.EqualTo(1));
        }
    }
}
