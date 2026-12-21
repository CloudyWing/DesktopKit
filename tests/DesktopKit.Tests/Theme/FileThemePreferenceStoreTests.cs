using System.Text;
using System.Text.Json;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Theme;

[TestFixture]
public sealed class FileThemePreferenceStoreTests {
    private string workDirectory = null!;
    private AtomicFileStore atomicStore = null!;
    private ListLogger<FileThemePreferenceStore> logger = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
        atomicStore = new AtomicFileStore(workDirectory);
        logger = new ListLogger<FileThemePreferenceStore>();
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public async Task SaveAsync_Dark_NewInstanceLoadsDarkAsync() {
        FileThemePreferenceStore writer = new(atomicStore, logger: logger);

        await writer.SaveAsync(ThemeMode.Dark, CancellationToken.None);
        FileThemePreferenceStore reader = new(new AtomicFileStore(workDirectory), logger: logger);

        Assert.That(reader.Load(), Is.EqualTo(ThemeMode.Dark));
        Assert.That(logger.Entries, Is.Empty);
    }

    [Test]
    public async Task SaveAsync_Dark_WritesIndentedUtf8JsonWithModeStringAsync() {
        FileThemePreferenceStore store = new(atomicStore);

        await store.SaveAsync(ThemeMode.Dark, CancellationToken.None);

        byte[] bytes = File.ReadAllBytes(Path.Combine(workDirectory, "theme.json"));
        using JsonDocument document = JsonDocument.Parse(bytes);
        using (Assert.EnterMultipleScope()) {
            Assert.That(document.RootElement.GetProperty("Mode").GetString(), Is.EqualTo("Dark"));
            Assert.That(bytes.Take(3), Is.Not.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));
            Assert.That(Encoding.UTF8.GetString(bytes), Does.Contain("\n"));
        }
    }

    [TestCase("{\"Mode\":\"Light\"}", ThemeMode.Light)]
    [TestCase("{ \"Mode\": \"Dark\" }", ThemeMode.Dark)]
    [TestCase("{\"Mode\":\"System\"}", ThemeMode.System)]
    public void Load_ExistingValidFile_ReturnsStoredMode(string json, ThemeMode expected) {
        File.WriteAllText(Path.Combine(workDirectory, "theme.json"), json);
        FileThemePreferenceStore store = new(atomicStore, logger: logger);

        ThemeMode result = store.Load();

        Assert.That(result, Is.EqualTo(expected));
        Assert.That(logger.Entries, Is.Empty);
    }

    [Test]
    public void Load_CustomRelativePath_ReadsThatFile() {
        File.WriteAllText(Path.Combine(workDirectory, "custom.json"), "{\"Mode\":\"Light\"}");
        FileThemePreferenceStore store = new(atomicStore, "custom.json");

        Assert.That(store.Load(), Is.EqualTo(ThemeMode.Light));
    }

    [Test]
    public void ThemeService_StoreFileHasDark_ModeReflectsFile() {
        File.WriteAllText(Path.Combine(workDirectory, "theme.json"), "{\"Mode\":\"Dark\"}");

        ThemeService service = new(new FileThemePreferenceStore(atomicStore));

        Assert.That(service.Mode, Is.EqualTo(ThemeMode.Dark));
    }

    [Test]
    public async Task ServiceProvider_RegisteredWithStorage_ResolvesAndUsesDefaultRelativePathAsync() {
        ServiceCollection services = new();
        services.AddDesktopKitStorage("DesktopKitTests.App", options => options.RootOverride = workDirectory);
        services.AddSingleton<IThemePreferenceStore, FileThemePreferenceStore>();
        using ServiceProvider provider = services.BuildServiceProvider();

        IThemePreferenceStore store = provider.GetRequiredService<IThemePreferenceStore>();
        await store.SaveAsync(ThemeMode.Light, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(store, Is.TypeOf<FileThemePreferenceStore>());
            Assert.That(File.Exists(Path.Combine(workDirectory, FileThemePreferenceStore.DefaultRelativePath)), Is.True);
            Assert.That(store.Load(), Is.EqualTo(ThemeMode.Light));
        }
    }

    [Test]
    public void Load_FileMissing_ReturnsSystemWithOneInformationAndCreatesNothing() {
        FileThemePreferenceStore store = new(atomicStore, logger: logger);

        ThemeMode result = store.Load();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ThemeMode.System));
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Information), Has.Count.EqualTo(1));
            Assert.That(Directory.GetFileSystemEntries(workDirectory), Is.Empty);
        }
    }

    [TestCase("{ not json")]
    [TestCase("")]
    [TestCase("null")]
    [TestCase("{\"Mode\":42}")]
    [TestCase("{\"Mode\":\"Purple\"}")]
    public void Load_UnusableContent_ReturnsSystemWithOneWarningAndLeavesFileUntouched(string content) {
        string path = Path.Combine(workDirectory, "theme.json");
        byte[] original = Encoding.UTF8.GetBytes(content);
        File.WriteAllBytes(path, original);
        FileThemePreferenceStore store = new(atomicStore, logger: logger);

        ThemeMode result = store.Load();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ThemeMode.System));
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
            Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(logger.Entries[0].Exception, Is.Not.Null);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
            Assert.That(
                Directory.GetFileSystemEntries(workDirectory).Select(Path.GetFileName),
                Is.EqualTo(new[] { "theme.json" })
            );
        }
    }

    [Test]
    public void Load_FileLocked_ReturnsSystemWithOneWarning() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "theme.json");
        File.WriteAllText(path, "{\"Mode\":\"Dark\"}");
        using FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.None);
        FileThemePreferenceStore store = new(atomicStore, logger: logger);

        ThemeMode result = store.Load();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ThemeMode.System));
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
            Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(logger.Entries[0].Exception, Is.InstanceOf<IOException>());
        }
    }

    [Test]
    public void SaveAsync_FileLocked_ThrowsIOException() {
        Assume.That(OperatingSystem.IsWindows());
        string path = Path.Combine(workDirectory, "theme.json");
        File.WriteAllText(path, "{\"Mode\":\"Dark\"}");
        using FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.None);
        FileThemePreferenceStore store = new(atomicStore);

        Assert.ThrowsAsync<IOException>(async () => await store.SaveAsync(ThemeMode.Light, CancellationToken.None));
    }

    [Test]
    public void Constructor_InvalidArguments_Throw() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => new FileThemePreferenceStore(null!));
            Assert.Throws<ArgumentException>(() => new FileThemePreferenceStore(atomicStore, " "));
        }
    }
}
