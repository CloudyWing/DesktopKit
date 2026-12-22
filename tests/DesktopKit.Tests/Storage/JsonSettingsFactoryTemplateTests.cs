using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Storage;

[TestFixture]
public sealed class JsonSettingsFactoryTemplateTests {
    private const string CurrentTemplate = "{\n        \"schemaVersion\": 3,\n   \"displayName\":\"Factory\", \"theme\" : \"dark\"\n}";

    private string workDirectory = null!;
    private string rootDirectory = null!;
    private AtomicFileStore fileStore = null!;
    private int templateCalls;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        rootDirectory = Path.Combine(workDirectory, "root");
        Directory.CreateDirectory(rootDirectory);
        fileStore = new AtomicFileStore(rootDirectory);
        templateCalls = 0;
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public async Task LoadAsync_FileMissingAndTemplate_CreatesFileFromTemplateVerbatimAsync() {
        byte[] template = Bytes(CurrentTemplate);
        ListLogger<JsonSettingsStore<VersionedSettings>> logger = new();
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.FactoryTemplate = () => Count(template), logger);

        JsonSettingsLoadResult<VersionedSettings> created = await store.LoadAsync();
        JsonSettingsLoadResult<VersionedSettings> second = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(created.Status, Is.EqualTo(JsonSettingsLoadStatus.CreatedFromTemplate));
            Assert.That(created.Value!.DisplayName, Is.EqualTo("Factory"));
            Assert.That(created.FileVersion, Is.EqualTo(3));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(template));
            Assert.That(created.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(template)));
            Assert.That(second.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(templateCalls, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Information).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 2206 }));
        }
    }

    [Test]
    public async Task LoadAsync_FileMissingAndTemplateWithoutVersioning_CreatesFileVerbatimAsync() {
        byte[] template = Bytes("{ \"DisplayName\" :  \"Plain\" }");
        JsonSettingsStore<VersionedSettings> store = new(
            fileStore,
            "settings.json",
            () => new VersionedSettings(),
            new JsonSettingsStoreOptions<VersionedSettings> { FactoryTemplate = () => Count(template) }
        );

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.CreatedFromTemplate));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("Plain"));
            Assert.That(result.FileVersion, Is.Null);
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(template));
        }
    }

    [Test]
    public async Task LoadAsync_TemplateOlderVersion_WritesMigratedContentAsync() {
        byte[] template = Bytes("{\"schemaVersion\":1,\"name\":\"Old template\"}");
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.FactoryTemplate = () => Count(template));

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        byte[] written = File.ReadAllBytes(SettingsPath);
        JsonObject disk = JsonNode.Parse(written)!.AsObject();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.CreatedFromTemplate));
            Assert.That(result.FileVersion, Is.EqualTo(1));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("Old template"));
            Assert.That(result.Value.Theme, Is.EqualTo("light"));
            Assert.That(written, Is.Not.EqualTo(template));
            Assert.That((int?)disk["schemaVersion"], Is.EqualTo(3));
            Assert.That(result.Sha256, Is.EqualTo(AtomicFileStore.ComputeSha256(written)));
        }
    }

    [Test]
    public async Task LoadAsync_TemplateReturnsNull_ReturnsNotFoundAndCreatesNothingAsync() {
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.FactoryTemplate = () => Count(null));

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.NotFound));
            Assert.That(result.Value, Is.Not.Null);
            Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
        }
    }

    [Test]
    public async Task LoadAsync_TemplateCreatesFileExternally_RereadsAsync() {
        byte[] external = Bytes("{\"schemaVersion\":3,\"displayName\":\"External\"}");
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.FactoryTemplate = () => {
            File.WriteAllBytes(SettingsPath, external);
            return Count(Bytes(CurrentTemplate));
        });

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(result.Value!.DisplayName, Is.EqualTo("External"));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(external));
            Assert.That(templateCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task LoadAsync_TwoParallelLoadsWithTemplate_ExactlyOneCreatesAsync() {
        byte[] template = Bytes(CurrentTemplate);
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.FactoryTemplate = () => Count(template));

        JsonSettingsLoadResult<VersionedSettings>[] results = await Task.WhenAll(store.LoadAsync(), store.LoadAsync());

        using (Assert.EnterMultipleScope()) {
            Assert.That(results.Count(result => result.Status == JsonSettingsLoadStatus.CreatedFromTemplate), Is.EqualTo(1));
            Assert.That(results.Count(result => result.Status == JsonSettingsLoadStatus.Loaded), Is.EqualTo(1));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(template));
        }
    }

    [Test]
    public async Task UpdateAsync_FileMissingWithTemplate_AppliesToTemplateValueAsync() {
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.FactoryTemplate = () => Count(Bytes(CurrentTemplate)));
        string? receivedName = null;

        JsonSettingsSaveResult<VersionedSettings> result = await store.UpdateAsync(settings => {
            receivedName = settings.DisplayName;
            settings.Count = 9;
            return settings;
        });

        JsonObject disk = JsonNode.Parse(File.ReadAllBytes(SettingsPath))!.AsObject();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsSaveStatus.Saved));
            Assert.That(result.Attempts, Is.EqualTo(1));
            Assert.That(receivedName, Is.EqualTo("Factory"));
            Assert.That((int?)disk["count"], Is.EqualTo(9));
            Assert.That((string?)disk["displayName"], Is.EqualTo("Factory"));
        }
    }

    [TestCase("{ not json", false)]
    [TestCase(CurrentTemplate, true)]
    [TestCase("{\"schemaVersion\":4,\"displayName\":\"Future\"}", false)]
    [TestCase("{\"displayName\":\"No version\"}", false)]
    public async Task LoadAsync_InvalidTemplate_ThrowsInvalidDataExceptionAndCreatesNothingAsync(string template, bool validateReturnsFalse) {
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => {
            options.FactoryTemplate = () => Count(Bytes(template));
            options.Validate = validateReturnsFalse ? _ => false : null;
        });

        await Assert.ThrowsAsync<InvalidDataException>(async () => await store.LoadAsync());

        Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
    }

    [Test]
    public async Task LoadAsync_TemplateThrows_PropagatesAndCreatesNothingAsync() {
        JsonSettingsStore<VersionedSettings> store = CreateStore(
            options => options.FactoryTemplate = () => throw new InvalidOperationException("template source missing")
        );

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.LoadAsync());

        Assert.That(Directory.GetFileSystemEntries(rootDirectory), Is.Empty);
    }

    [Test]
    public async Task LoadAsync_FileExists_DoesNotInvokeTemplateAsync() {
        File.WriteAllText(SettingsPath, "{\"schemaVersion\":3,\"displayName\":\"Existing\"}");
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.FactoryTemplate = () => Count(Bytes(CurrentTemplate)));

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Loaded));
            Assert.That(templateCalls, Is.Zero);
        }
    }

    [Test]
    public async Task LoadAsync_CorruptFileWithTemplate_ReturnsCorruptAndKeepsFileAsync() {
        byte[] corrupt = Bytes("{ not json");
        File.WriteAllBytes(SettingsPath, corrupt);
        JsonSettingsStore<VersionedSettings> store = CreateStore(options => options.FactoryTemplate = () => Count(Bytes(CurrentTemplate)));

        JsonSettingsLoadResult<VersionedSettings> result = await store.LoadAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(JsonSettingsLoadStatus.Corrupt));
            Assert.That(File.ReadAllBytes(SettingsPath), Is.EqualTo(corrupt));
            Assert.That(templateCalls, Is.Zero);
        }
    }

    private string SettingsPath => Path.Combine(rootDirectory, "settings.json");

    private byte[]? Count(byte[]? template) {
        templateCalls++;
        return template;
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
            Versioning = new JsonSettingsVersioning(3)
                .AddStep(1, 2, root => {
                    JsonNode? name = root["name"];
                    root.Remove("name");
                    root["displayName"] = name;
                })
                .AddStep(2, 3, root => root["theme"] = "light")
        };
        configure?.Invoke(options);
        return new JsonSettingsStore<VersionedSettings>(fileStore, "settings.json", () => new VersionedSettings(), options, logger);
    }

    private static byte[] Bytes(string text) {
        return Encoding.UTF8.GetBytes(text);
    }

    public sealed class VersionedSettings {
        public string DisplayName { get; set; } = "default";

        public string Theme { get; set; } = "dark";

        public int Count { get; set; }
    }
}
