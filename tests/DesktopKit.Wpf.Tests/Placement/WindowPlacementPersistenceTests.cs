using System.IO;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Placement;

[TestFixture]
public sealed class WindowPlacementPersistenceTests {
    // 以下兩個範本是既有 window.json 的格式基準（改動前的程式碼實際寫出），不隨成員名稱或混淆改變。
    private const string FullTemplate = """
        {
          "Left": -1920,
          "Top": 40,
          "Width": 1280,
          "Height": 720,
          "Dpi": 144,
          "IsMaximized": true,
          "schemaVersion": 1
        }
        """;

    private const string EmptyTemplate = """
        {
          "Left": null,
          "Top": null,
          "Width": null,
          "Height": null,
          "Dpi": 0,
          "IsMaximized": false,
          "schemaVersion": 1
        }
        """;

    private string root = null!;
    private AtomicFileStore store = null!;
    private ListLogger<WindowPlacementPersistenceTests> logger = null!;

    [SetUp]
    public void SetUp() {
        root = Path.Combine(Path.GetTempPath(), "DesktopKitPlacementTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        store = new AtomicFileStore(new UserDataDirectory("PlacementTests", new UserDataDirectoryOptions { RootOverride = root }));
        logger = new ListLogger<WindowPlacementPersistenceTests>();
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(root, true);
    }

    [Test]
    public async Task LoadAsync_NoFile_ReturnsNoMemoryAndDoesNotCreateFileAsync() {
        WindowPlacementPersistence sut = CreateSut();

        WindowPlacementSettings? result = await sut.LoadAsync(CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(File.Exists(Path.Combine(root, "window.json")), Is.False);
        }
    }

    [Test]
    public async Task SaveThenLoad_RoundTripsSettingsWithSchemaVersion1Async() {
        WindowPlacementPersistence sut = CreateSut();
        await sut.LoadAsync(CancellationToken.None);

        bool saved = await sut.SaveAsync(
            new WindowPlacementSettings { Left = 10, Top = 20, Width = 300, Height = 200, Dpi = 120, IsMaximized = true },
            CancellationToken.None
        );
        WindowPlacementSettings? loaded = await CreateSut().LoadAsync(CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(saved, Is.True);
            Assert.That(loaded, Is.Not.Null);
            Assert.That((loaded!.Left, loaded.Top, loaded.Width, loaded.Height), Is.EqualTo((10, 20, 300, 200)));
            Assert.That(loaded.Dpi, Is.EqualTo(120));
            Assert.That(loaded.IsMaximized, Is.True);
            Assert.That(await File.ReadAllTextAsync(Path.Combine(root, "window.json")), Does.Contain("\"schemaVersion\": 1"));
        }
    }

    [Test]
    public async Task LoadAsync_CustomFileName_UsesThatFileAsync() {
        WindowPlacementPersistence sut = CreateSut("other.json");
        await sut.LoadAsync(CancellationToken.None);

        await sut.SaveAsync(new WindowPlacementSettings { Left = 1, Top = 2, Width = 300, Height = 200 }, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.Exists(Path.Combine(root, "other.json")), Is.True);
            Assert.That(File.Exists(Path.Combine(root, "window.json")), Is.False);
        }
    }

    [Test]
    public async Task SaveAsync_Conflict_RetriesOnceWithCurrentHashAndSucceedsAsync() {
        WindowPlacementPersistence sut = CreateSut();
        await sut.LoadAsync(CancellationToken.None);
        // 載入之後另一個處理序建立了位置檔。
        await File.WriteAllTextAsync(Path.Combine(root, "window.json"), "{\"schemaVersion\":1,\"Left\":1,\"Top\":1,\"Width\":100,\"Height\":100,\"Dpi\":96,\"IsMaximized\":false}");

        bool saved = await sut.SaveAsync(new WindowPlacementSettings { Left = 50, Top = 60, Width = 300, Height = 200 }, CancellationToken.None);
        WindowPlacementSettings? loaded = await CreateSut().LoadAsync(CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(saved, Is.True);
            Assert.That(loaded!.Left, Is.EqualTo(50));
        }
    }

    [Test]
    public async Task SaveAsync_AfterLoadCorrupt_OverwritesCorruptFileExplicitlyAsync() {
        await File.WriteAllTextAsync(Path.Combine(root, "window.json"), "{{{ not json");
        WindowPlacementPersistence sut = CreateSut();
        await sut.LoadAsync(CancellationToken.None);

        bool saved = await sut.SaveAsync(new WindowPlacementSettings { Left = 5, Top = 6, Width = 300, Height = 200 }, CancellationToken.None);
        WindowPlacementSettings? loaded = await CreateSut().LoadAsync(CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(saved, Is.True);
            Assert.That(loaded!.Left, Is.EqualTo(5));
        }
    }

    [Test]
    public async Task LoadAsync_CorruptFile_ReturnsNoMemoryAndLogsEvent4871Async() {
        await File.WriteAllTextAsync(Path.Combine(root, "window.json"), "{{{ not json");
        WindowPlacementPersistence sut = CreateSut();

        WindowPlacementSettings? result = await sut.LoadAsync(CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(sut.IsSavingDisabled, Is.False);
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4871), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task LoadAsync_NewerSchemaVersion_ReturnsNoMemoryAndDisablesSavingAsync() {
        string path = Path.Combine(root, "window.json");
        string original = "{\"schemaVersion\":9,\"Left\":1,\"Top\":1,\"Width\":100,\"Height\":100}";
        await File.WriteAllTextAsync(path, original);
        WindowPlacementPersistence sut = CreateSut();

        WindowPlacementSettings? result = await sut.LoadAsync(CancellationToken.None);
        bool saved = await sut.SaveAsync(new WindowPlacementSettings { Left = 5, Top = 6, Width = 300, Height = 200 }, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(sut.IsSavingDisabled, Is.True);
            Assert.That(saved, Is.False);
            Assert.That(await File.ReadAllTextAsync(path), Is.EqualTo(original));
            Assert.That(logger.Of(LogLevel.Warning).Any(entry => entry.EventId.Id == 4874), Is.True);
        }
    }

    [Test]
    public async Task LoadAsync_IoException_ReturnsNoMemoryAndDoesNotThrowAsync() {
        string path = Path.Combine(root, "window.json");
        await File.WriteAllTextAsync(path, "{\"schemaVersion\":1}");
        WindowPlacementPersistence sut = CreateSut();

        // 獨占鎖定檔案，使讀取擲出 IOException。
        using FileStream locked = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        WindowPlacementSettings? result = await sut.LoadAsync(CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(sut.IsSavingDisabled, Is.True);
        }
    }

    [Test]
    public async Task LoadAsync_IoException_LogsEvent4871WithIoFailureStatusNotNotFoundAsync() {
        string path = Path.Combine(root, "window.json");
        await File.WriteAllTextAsync(path, "{\"schemaVersion\":1}");
        WindowPlacementPersistence sut = CreateSut();

        using FileStream locked = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        await sut.LoadAsync(CancellationToken.None);

        ListLogger<WindowPlacementPersistenceTests>.LogEntry entry = logger.Of(LogLevel.Warning).Single(item => item.EventId.Id == 4871);
        using (Assert.EnterMultipleScope()) {
            Assert.That(entry.Message, Does.Contain("IoFailure"));
            Assert.That(entry.Message, Does.Not.Contain("NotFound"));
            Assert.That(entry.Exception, Is.InstanceOf<IOException>());
        }
    }

    [Test]
    public async Task LoadAsync_OperationCancelled_ThrowsAsync() {
        WindowPlacementPersistence sut = CreateSut();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.CatchAsync<OperationCanceledException>(async () => await sut.LoadAsync(cancellation.Token));
    }

    [Test]
    public async Task SaveAsync_IoException_DoesNotThrowAndLogsEvent4873Async() {
        string path = Path.Combine(root, "window.json");
        WindowPlacementPersistence sut = CreateSut();
        await sut.LoadAsync(CancellationToken.None);
        await sut.SaveAsync(new WindowPlacementSettings { Left = 1, Top = 2, Width = 300, Height = 200 }, CancellationToken.None);

        using FileStream locked = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        bool saved = await sut.SaveAsync(new WindowPlacementSettings { Left = 9, Top = 9, Width = 300, Height = 200 }, CancellationToken.None);

        using (Assert.EnterMultipleScope()) {
            Assert.That(saved, Is.False);
            Assert.That(logger.Of(LogLevel.Warning).Any(entry => entry.EventId.Id == 4873), Is.True);
        }
    }

    [Test]
    public async Task SaveAsync_FixedValues_MatchesFixedFormatTemplateAsync() {
        WindowPlacementPersistence sut = CreateSut();
        await sut.LoadAsync(CancellationToken.None);

        await sut.SaveAsync(
            new WindowPlacementSettings { Left = -1920, Top = 40, Width = 1280, Height = 720, Dpi = 144, IsMaximized = true },
            CancellationToken.None
        );

        string content = await File.ReadAllTextAsync(Path.Combine(root, "window.json"));
        Assert.That(content.Replace("\r\n", "\n"), Is.EqualTo(FullTemplate));
    }

    [Test]
    public async Task SaveAsync_DefaultValues_MatchesFixedFormatTemplateAsync() {
        WindowPlacementPersistence sut = CreateSut();
        await sut.LoadAsync(CancellationToken.None);

        await sut.SaveAsync(new WindowPlacementSettings(), CancellationToken.None);

        string content = await File.ReadAllTextAsync(Path.Combine(root, "window.json"));
        Assert.That(content.Replace("\r\n", "\n"), Is.EqualTo(EmptyTemplate));
    }

    [Test]
    public async Task LoadAsync_FixedFormatTemplate_ReturnsSameValuesAsync() {
        await File.WriteAllTextAsync(Path.Combine(root, "window.json"), FullTemplate);

        WindowPlacementSettings? loaded = await CreateSut().LoadAsync(CancellationToken.None);

        Assert.That(loaded, Is.Not.Null);
        using (Assert.EnterMultipleScope()) {
            Assert.That(loaded!.Left, Is.EqualTo(-1920));
            Assert.That(loaded.Top, Is.EqualTo(40));
            Assert.That(loaded.Width, Is.EqualTo(1280));
            Assert.That(loaded.Height, Is.EqualTo(720));
            Assert.That(loaded.Dpi, Is.EqualTo(144));
            Assert.That(loaded.IsMaximized, Is.True);
            Assert.That(logger.Of(LogLevel.Warning), Is.Empty);
        }
    }

    [Test]
    public async Task LoadAsync_EmptyFormatTemplate_ReturnsDefaultValuesAsync() {
        await File.WriteAllTextAsync(Path.Combine(root, "window.json"), EmptyTemplate);

        WindowPlacementSettings? loaded = await CreateSut().LoadAsync(CancellationToken.None);

        Assert.That(loaded, Is.Not.Null);
        using (Assert.EnterMultipleScope()) {
            Assert.That(loaded!.Left, Is.Null);
            Assert.That(loaded.Top, Is.Null);
            Assert.That(loaded.Width, Is.Null);
            Assert.That(loaded.Height, Is.Null);
            Assert.That(loaded.Dpi, Is.Zero);
            Assert.That(loaded.IsMaximized, Is.False);
            Assert.That(logger.Of(LogLevel.Warning), Is.Empty);
        }
    }

    private WindowPlacementPersistence CreateSut(string fileName = "window.json") {
        return new WindowPlacementPersistence(store, fileName, logger);
    }
}
