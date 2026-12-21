using System.Text;
using System.Text.Json;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Updates;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

[TestFixture]
public sealed class FileUpdatePreferenceStoreTests {
    private string workDirectory = null!;
    private AtomicFileStore atomicStore = null!;
    private ListLogger<FileUpdatePreferenceStore> logger = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
        atomicStore = new AtomicFileStore(workDirectory);
        logger = new ListLogger<FileUpdatePreferenceStore>();
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public async Task SaveAutoCheckEnabledAsync_False_NewInstanceLoadsFalseAsync() {
        FileUpdatePreferenceStore writer = new(atomicStore, logger: logger);

        await writer.SaveAutoCheckEnabledAsync(false, CancellationToken.None);
        FileUpdatePreferenceStore reader = new(new AtomicFileStore(workDirectory), logger: logger);

        Assert.That(reader.LoadAutoCheckEnabled(), Is.False);
        Assert.That(logger.Entries, Is.Empty);
    }

    [Test]
    public async Task SaveAutoCheckEnabledAsync_False_WritesIndentedUtf8JsonAsync() {
        FileUpdatePreferenceStore store = new(atomicStore);

        await store.SaveAutoCheckEnabledAsync(false, CancellationToken.None);

        byte[] bytes = File.ReadAllBytes(Path.Combine(workDirectory, "updates.json"));
        using JsonDocument document = JsonDocument.Parse(bytes);
        using (Assert.EnterMultipleScope()) {
            Assert.That(document.RootElement.GetProperty("AutoCheckEnabled").GetBoolean(), Is.False);
            Assert.That(bytes.Take(3), Is.Not.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));
            Assert.That(Encoding.UTF8.GetString(bytes), Does.Contain("\n"));
        }
    }

    [TestCase("{\"AutoCheckEnabled\":false}", false)]
    [TestCase("{ \"AutoCheckEnabled\": true }", true)]
    public void LoadAutoCheckEnabled_ExistingValidFile_ReturnsStoredValue(string json, bool expected) {
        File.WriteAllText(Path.Combine(workDirectory, "updates.json"), json);
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        bool result = store.LoadAutoCheckEnabled();

        Assert.That(result, Is.EqualTo(expected));
        Assert.That(logger.Entries, Is.Empty);
    }

    [Test]
    public async Task ServiceProvider_RegisteredWithStorage_ResolvesAndUsesDefaultRelativePathAsync() {
        ServiceCollection services = new();
        services.AddDesktopKitStorage("DesktopKitTests.App", options => options.RootOverride = workDirectory);
        services.AddSingleton<IUpdatePreferenceStore, FileUpdatePreferenceStore>();
        using ServiceProvider provider = services.BuildServiceProvider();

        IUpdatePreferenceStore store = provider.GetRequiredService<IUpdatePreferenceStore>();
        await store.SaveAutoCheckEnabledAsync(false, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(store, Is.TypeOf<FileUpdatePreferenceStore>());
            Assert.That(File.Exists(Path.Combine(workDirectory, FileUpdatePreferenceStore.DefaultRelativePath)), Is.True);
            Assert.That(store.LoadAutoCheckEnabled(), Is.False);
        }
    }

    [Test]
    public void LoadAutoCheckEnabled_FileMissing_ReturnsTrueWithOneInformationAndCreatesNothing() {
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        bool result = store.LoadAutoCheckEnabled();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Information), Has.Count.EqualTo(1));
            Assert.That(Directory.GetFileSystemEntries(workDirectory), Is.Empty);
        }
    }

    [TestCase("{ not json")]
    [TestCase("")]
    [TestCase("null")]
    [TestCase("{\"AutoCheckEnabled\":\"yes\"}")]
    public void LoadAutoCheckEnabled_UnusableContent_ReturnsTrueWithOneWarningAndLeavesFileUntouched(string content) {
        string path = Path.Combine(workDirectory, "updates.json");
        byte[] original = Encoding.UTF8.GetBytes(content);
        File.WriteAllBytes(path, original);
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        bool result = store.LoadAutoCheckEnabled();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
            Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(logger.Entries[0].Exception, Is.Not.Null);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
            Assert.That(
                Directory.GetFileSystemEntries(workDirectory).Select(Path.GetFileName),
                Is.EqualTo(new[] { "updates.json" })
            );
        }
    }

    [Test]
    public void LoadAutoCheckEnabled_FileLocked_ReturnsTrueWithOneWarning() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "updates.json");
        File.WriteAllText(path, "{\"AutoCheckEnabled\":false}");
        using FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.None);
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        bool result = store.LoadAutoCheckEnabled();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
            Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(logger.Entries[0].Exception, Is.InstanceOf<IOException>());
        }
    }

    [Test]
    public void SaveAutoCheckEnabledAsync_FileLocked_ThrowsIOException() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "updates.json");
        File.WriteAllText(path, "{\"AutoCheckEnabled\":false}");
        using FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.None);
        FileUpdatePreferenceStore store = new(atomicStore);

        Assert.ThrowsAsync<IOException>(async () => await store.SaveAutoCheckEnabledAsync(true, CancellationToken.None));
    }

    [TestCase(UpdateDownloadMode.Manual)]
    [TestCase(UpdateDownloadMode.Automatic)]
    public async Task SaveDownloadMode_ThenLoad_RoundTripsAsync(UpdateDownloadMode mode) {
        FileUpdatePreferenceStore writer = new(atomicStore, logger: logger);

        await writer.SaveDownloadModeAsync(mode, CancellationToken.None);
        FileUpdatePreferenceStore reader = new(new AtomicFileStore(workDirectory), logger: logger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(reader.LoadDownloadMode(), Is.EqualTo(mode));
            Assert.That(logger.Entries, Is.Empty);
        }
    }

    [Test]
    public async Task SaveDownloadMode_Manual_WritesModeNameAsStringAsync() {
        FileUpdatePreferenceStore store = new(atomicStore);

        await store.SaveDownloadModeAsync(UpdateDownloadMode.Manual, CancellationToken.None);

        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(workDirectory, "updates.json")));
        Assert.That(document.RootElement.GetProperty("DownloadMode").GetString(), Is.EqualTo("Manual"));
    }

    [Test]
    public async Task SaveAutoCheckEnabled_KeepsDownloadModeAsync() {
        FileUpdatePreferenceStore store = new(atomicStore);
        await store.SaveDownloadModeAsync(UpdateDownloadMode.Manual, CancellationToken.None);

        await store.SaveAutoCheckEnabledAsync(false, CancellationToken.None);
        FileUpdatePreferenceStore reader = new(new AtomicFileStore(workDirectory));

        using (Assert.EnterMultipleScope()) {
            Assert.That(reader.LoadAutoCheckEnabled(), Is.False);
            Assert.That(reader.LoadDownloadMode(), Is.EqualTo(UpdateDownloadMode.Manual));
        }
    }

    [Test]
    public async Task SaveDownloadMode_KeepsAutoCheckEnabledAsync() {
        FileUpdatePreferenceStore store = new(atomicStore);
        await store.SaveAutoCheckEnabledAsync(false, CancellationToken.None);

        await store.SaveDownloadModeAsync(UpdateDownloadMode.Manual, CancellationToken.None);
        FileUpdatePreferenceStore reader = new(new AtomicFileStore(workDirectory));

        using (Assert.EnterMultipleScope()) {
            Assert.That(reader.LoadAutoCheckEnabled(), Is.False);
            Assert.That(reader.LoadDownloadMode(), Is.EqualTo(UpdateDownloadMode.Manual));
        }
    }

    [Test]
    public async Task SaveBoth_Concurrently_KeepsBothValuesAsync() {
        FileUpdatePreferenceStore store = new(atomicStore);

        await Task.WhenAll(
            Enumerable.Range(0, 20).Select(index => index % 2 == 0
                ? store.SaveAutoCheckEnabledAsync(false, CancellationToken.None)
                : store.SaveDownloadModeAsync(UpdateDownloadMode.Manual, CancellationToken.None)
            )
        );
        FileUpdatePreferenceStore reader = new(new AtomicFileStore(workDirectory));

        using (Assert.EnterMultipleScope()) {
            Assert.That(reader.LoadAutoCheckEnabled(), Is.False);
            Assert.That(reader.LoadDownloadMode(), Is.EqualTo(UpdateDownloadMode.Manual));
        }
    }

    [Test]
    public void LoadDownloadMode_FileMissing_ReturnsNull() {
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        UpdateDownloadMode? result = store.LoadDownloadMode();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(logger.Of(LogLevel.Information), Has.Count.EqualTo(1));
            Assert.That(Directory.GetFileSystemEntries(workDirectory), Is.Empty);
        }
    }

    [Test]
    public void LoadDownloadMode_LegacyFileWithoutField_ReturnsNull() {
        File.WriteAllText(Path.Combine(workDirectory, "updates.json"), "{ \"AutoCheckEnabled\": false }");
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        UpdateDownloadMode? result = store.LoadDownloadMode();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(logger.Entries, Is.Empty);
        }
    }

    [TestCase("{ \"DownloadMode\": \"Sometimes\" }")]
    [TestCase("{ \"DownloadMode\": true }")]
    [TestCase("{ not json")]
    public void LoadDownloadMode_UnusableContent_ReturnsNullWithOneWarning(string content) {
        File.WriteAllText(Path.Combine(workDirectory, "updates.json"), content);
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        UpdateDownloadMode? result = store.LoadDownloadMode();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [TestCase("{ \"DownloadMode\": 99 }")]
    [TestCase("{ \"DownloadMode\": -1 }")]
    public void LoadDownloadMode_UndefinedIntegerValue_ReturnsNullWithOneWarning(string content) {
        File.WriteAllText(Path.Combine(workDirectory, "updates.json"), content);
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        UpdateDownloadMode? result = store.LoadDownloadMode();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [TestCase("{ \"AutoCheckEnabled\": false, \"DownloadMode\": \"Sometimes\" }")]
    [TestCase("{ \"AutoCheckEnabled\": false, \"DownloadMode\": true }")]
    [TestCase("{ \"AutoCheckEnabled\": false, \"DownloadMode\": 99 }")]
    public void Load_UnrecognizedDownloadMode_KeepsAutoCheckEnabledAndFallsBackOnlyDownloadMode(string content) {
        File.WriteAllText(Path.Combine(workDirectory, "updates.json"), content);
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        bool autoCheck = store.LoadAutoCheckEnabled();
        UpdateDownloadMode? mode = store.LoadDownloadMode();

        using (Assert.EnterMultipleScope()) {
            Assert.That(autoCheck, Is.False);
            Assert.That(mode, Is.Null);
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [TestCase("{ \"DownloadMode\": \"manual\" }", UpdateDownloadMode.Manual)]
    [TestCase("{ \"DownloadMode\": \"Automatic\" }", UpdateDownloadMode.Automatic)]
    [TestCase("{ \"DownloadMode\": 1 }", UpdateDownloadMode.Manual)]
    public void LoadDownloadMode_RecognizedValue_ReturnsModeWithoutWarning(string content, UpdateDownloadMode expected) {
        File.WriteAllText(Path.Combine(workDirectory, "updates.json"), content);
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        UpdateDownloadMode? mode = store.LoadDownloadMode();

        using (Assert.EnterMultipleScope()) {
            Assert.That(mode, Is.EqualTo(expected));
            Assert.That(logger.Of(LogLevel.Warning), Is.Empty);
        }
    }

    [Test]
    public void Load_BothPreferencesReadBackToBack_ReadsFileAndLogsOnce() {
        FileUpdatePreferenceStore missing = new(atomicStore, logger: logger);

        bool autoCheck = missing.LoadAutoCheckEnabled();
        UpdateDownloadMode? mode = missing.LoadDownloadMode();

        using (Assert.EnterMultipleScope()) {
            Assert.That(autoCheck, Is.True);
            Assert.That(mode, Is.Null);
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void Load_CorruptFileReadBackToBack_LogsWarningOnce() {
        File.WriteAllText(Path.Combine(workDirectory, "updates.json"), "{ not json");
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);

        _ = store.LoadAutoCheckEnabled();
        _ = store.LoadDownloadMode();

        Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Load_AfterSave_ReflectsSavedValuesAsync() {
        FileUpdatePreferenceStore store = new(atomicStore, logger: logger);
        _ = store.LoadAutoCheckEnabled();

        await store.SaveAutoCheckEnabledAsync(false, CancellationToken.None);
        await store.SaveDownloadModeAsync(UpdateDownloadMode.Manual, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(store.LoadAutoCheckEnabled(), Is.False);
            Assert.That(store.LoadDownloadMode(), Is.EqualTo(UpdateDownloadMode.Manual));
        }
    }

    [Test]
    public async Task SaveDownloadMode_CorruptFile_OverwritesWithDefaultsAndModeAsync() {
        File.WriteAllText(Path.Combine(workDirectory, "updates.json"), "{ not json");
        FileUpdatePreferenceStore store = new(atomicStore);

        await store.SaveDownloadModeAsync(UpdateDownloadMode.Manual, CancellationToken.None);
        FileUpdatePreferenceStore reader = new(new AtomicFileStore(workDirectory));

        using (Assert.EnterMultipleScope()) {
            Assert.That(reader.LoadAutoCheckEnabled(), Is.True);
            Assert.That(reader.LoadDownloadMode(), Is.EqualTo(UpdateDownloadMode.Manual));
        }
    }

    [Test]
    public void Constructor_InvalidArguments_Throw() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => new FileUpdatePreferenceStore(null!));
            Assert.Throws<ArgumentException>(() => new FileUpdatePreferenceStore(atomicStore, " "));
        }
    }
}
