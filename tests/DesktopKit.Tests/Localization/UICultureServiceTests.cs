using System.Globalization;
using System.Text;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Localization;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Localization;

[TestFixture]
public sealed class UICultureServiceTests {
    private static readonly CultureInfo SystemCulture = CultureInfo.GetCultureInfo("zh-TW");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private string workDirectory = null!;
    private AtomicFileStore store = null!;
    private CultureInfo? originalDefaultUICulture;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
        store = new AtomicFileStore(workDirectory);
        originalDefaultUICulture = CultureInfo.DefaultThreadCurrentUICulture;
    }

    [TearDown]
    public void TearDown() {
        CultureInfo.DefaultThreadCurrentUICulture = originalDefaultUICulture;
        Directory.Delete(workDirectory, true);
    }

    [Test]
    public async Task SystemCulture_AnyState_ReturnsConstructorSystemCultureAsync() {
        UICultureService neverChosen = new(store, SystemCulture, English);
        UICultureService afterChange = new(store, SystemCulture);
        await afterChange.SetCultureAsync(English);

        using (Assert.EnterMultipleScope()) {
            Assert.That(neverChosen.SystemCulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(neverChosen.SelectedCulture, Is.Null);
            Assert.That(neverChosen.EffectiveCulture.Name, Is.EqualTo("en-US"));
            Assert.That(afterChange.SystemCulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(afterChange.EffectiveCulture.Name, Is.EqualTo("en-US"));
        }
    }

    [Test]
    public async Task SetCultureAsync_English_SavesAppliesAndRaisesEventAsync() {
        UICultureService service = new(store, SystemCulture);
        int raised = 0;
        service.CultureChanged += (_, _) => raised++;

        UICultureChangeResult result = await service.SetCultureAsync(English);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(UICultureChangeResult.Applied));
            Assert.That(service.SelectedCulture?.Name, Is.EqualTo("en-US"));
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("en-US"));
            Assert.That(DesktopKitLocalization.UICulture?.Name, Is.EqualTo("en-US"));
            Assert.That(CultureInfo.DefaultThreadCurrentUICulture?.Name, Is.EqualTo("en-US"));
            Assert.That(raised, Is.EqualTo(1));
            Assert.That(File.ReadAllText(Path.Combine(workDirectory, "ui-culture.json")), Does.Contain("en-US"));
            Assert.That(new UICultureService(store, SystemCulture).SelectedCulture?.Name, Is.EqualTo("en-US"));
        }
    }

    [Test]
    public async Task SetCultureAsync_SameSelection_ReturnsUnchangedWithoutEventAsync() {
        UICultureService service = new(store, SystemCulture);
        await service.SetCultureAsync(English);
        int raised = 0;
        service.CultureChanged += (_, _) => raised++;

        UICultureChangeResult result = await service.SetCultureAsync(CultureInfo.GetCultureInfo("en-US"));
        UICultureChangeResult followSystem = await new UICultureService(new AtomicFileStore(Path.Combine(workDirectory, "other")), SystemCulture)
            .SetCultureAsync(null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(UICultureChangeResult.Unchanged));
            Assert.That(followSystem, Is.EqualTo(UICultureChangeResult.Unchanged));
            Assert.That(raised, Is.Zero);
        }
    }

    [Test]
    public async Task SetCultureAsync_NullWhenNeverChosenAndDefaultIsSystem_SavesChoiceSoLaterDefaultIsIgnoredAsync() {
        UICultureService service = new(store, SystemCulture);
        int raised = 0;
        service.CultureChanged += (_, _) => raised++;

        UICultureChangeResult result = await service.SetCultureAsync(null);
        UICultureService restarted = new(store, SystemCulture, English);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(UICultureChangeResult.Unchanged));
            Assert.That(raised, Is.Zero);
            Assert.That(restarted.EffectiveCulture.Name, Is.EqualTo(SystemCulture.Name));
        }
    }

    [Test]
    public async Task SetCultureAsync_NullAfterEnglish_FollowsSystemAndSavesNullAsync() {
        UICultureService service = new(store, SystemCulture);
        await service.SetCultureAsync(English);

        UICultureChangeResult result = await service.SetCultureAsync(null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(UICultureChangeResult.Applied));
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(DesktopKitLocalization.UICulture?.Name, Is.EqualTo("zh-TW"));
            Assert.That(new UICultureService(store, SystemCulture, English).SelectedCulture, Is.Null);
            Assert.That(new UICultureService(store, SystemCulture, English).EffectiveCulture.Name, Is.EqualTo("zh-TW"));
        }
    }

    [Test]
    public async Task SetCultureAsync_InvariantCulture_ThrowsAndDoesNotSaveAsync() {
        UICultureService service = new(store, SystemCulture);
        int raised = 0;
        service.CultureChanged += (_, _) => raised++;

        await Assert.ThrowsAsync<ArgumentException>(async () => await service.SetCultureAsync(CultureInfo.InvariantCulture));

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.Exists(Path.Combine(workDirectory, "ui-culture.json")), Is.False);
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(raised, Is.Zero);
        }
    }

    [Test]
    public async Task SetCultureAsync_SaveFails_ReturnsSaveFailedAndKeepsLanguageAsync() {
        // 讓寫入失敗：根目錄的位置被一個檔案占用。
        string blocked = Path.Combine(workDirectory, "blocked");
        File.WriteAllText(blocked, "file");
        UICultureService service = new(new AtomicFileStore(blocked), SystemCulture);
        int raised = 0;
        service.CultureChanged += (_, _) => raised++;

        UICultureChangeResult result = await service.SetCultureAsync(English);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(UICultureChangeResult.SaveFailed));
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(DesktopKitLocalization.UICulture, Is.Null);
            Assert.That(raised, Is.Zero);
        }
    }

    [Test]
    public async Task Constructor_SavedValue_IsSelectedAndEffectiveAsync() {
        await new UICultureService(store, SystemCulture).SetCultureAsync(English);

        UICultureService restarted = new(store, SystemCulture);

        using (Assert.EnterMultipleScope()) {
            Assert.That(restarted.SelectedCulture?.Name, Is.EqualTo("en-US"));
            Assert.That(restarted.EffectiveCulture.Name, Is.EqualTo("en-US"));
        }
    }

    [Test]
    public void Constructor_NeverChosenWithDefault_UsesDefaultAndSelectedIsNull() {
        UICultureService service = new(store, SystemCulture, defaultUICulture: English);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("en-US"));
        }
    }

    [Test]
    public async Task SetCultureAsync_NullWhenDefaultDiffersFromSystem_AppliesSystemCultureAndSavesAsync() {
        UICultureService service = new(store, SystemCulture, defaultUICulture: English);
        int raised = 0;
        service.CultureChanged += (_, _) => raised++;

        UICultureChangeResult result = await service.SetCultureAsync(null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(UICultureChangeResult.Applied));
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(DesktopKitLocalization.UICulture?.Name, Is.EqualTo("zh-TW"));
            Assert.That(CultureInfo.DefaultThreadCurrentUICulture?.Name, Is.EqualTo("zh-TW"));
            Assert.That(raised, Is.EqualTo(1));
            Assert.That(File.ReadAllText(Path.Combine(workDirectory, "ui-culture.json")), Does.Contain("null"));
        }
    }

    [Test]
    public async Task Constructor_SavedFollowSystemWithDefault_UsesSystemCultureAfterRestartAsync() {
        await new UICultureService(store, SystemCulture, defaultUICulture: English).SetCultureAsync(null);

        UICultureService restarted = new(store, SystemCulture, defaultUICulture: English);

        using (Assert.EnterMultipleScope()) {
            Assert.That(restarted.SelectedCulture, Is.Null);
            Assert.That(restarted.EffectiveCulture.Name, Is.EqualTo("zh-TW"));
        }
    }

    [Test]
    public async Task Constructor_SavedSpecificCultureWithDefault_UsesSavedCultureAsync() {
        await new UICultureService(store, SystemCulture, defaultUICulture: English).SetCultureAsync(CultureInfo.GetCultureInfo("ja-JP"));

        UICultureService restarted = new(store, SystemCulture, defaultUICulture: English);

        using (Assert.EnterMultipleScope()) {
            Assert.That(restarted.SelectedCulture?.Name, Is.EqualTo("ja-JP"));
            Assert.That(restarted.EffectiveCulture.Name, Is.EqualTo("ja-JP"));
        }
    }

    [TestCase("{ not json")]
    [TestCase("{ \"Culture\": \"not a culture!!\" }")]
    public async Task Constructor_CorruptFileWithDefault_UsesDefaultAndKeepsFileAsync(string content) {
        await store.WriteAsync("ui-culture.json", Encoding.UTF8.GetBytes(content));

        UICultureService service = new(store, SystemCulture, defaultUICulture: English);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("en-US"));
            Assert.That(File.ReadAllText(Path.Combine(workDirectory, "ui-culture.json")), Is.EqualTo(content));
        }
    }

    [TestCase("{ not json")]
    [TestCase("[]")]
    [TestCase("{ \"Culture\": 5 }")]
    [TestCase("{ \"Culture\": \"\" }")]
    [TestCase("{ \"Culture\": \"not a culture!!\" }")]
    [TestCase("{ }")]
    public async Task Constructor_InvalidContent_UsesDefaultKeepsFileAndLogsWarningAsync(string content) {
        await store.WriteAsync("ui-culture.json", Encoding.UTF8.GetBytes(content));
        ListLogger<UICultureService> logger = new();

        UICultureService service = new(store, SystemCulture, English, logger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("en-US"));
            Assert.That(File.ReadAllText(Path.Combine(workDirectory, "ui-culture.json")), Is.EqualTo(content));
            Assert.That(logger.Of(Microsoft.Extensions.Logging.LogLevel.Warning), Is.Not.Empty);
        }
    }

    [Test]
    public void Constructor_FileMissing_UsesDefaultWithoutWarning() {
        ListLogger<UICultureService> logger = new();

        UICultureService service = new(store, SystemCulture, English, logger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("en-US"));
            Assert.That(logger.Of(Microsoft.Extensions.Logging.LogLevel.Warning), Is.Empty);
        }
    }

    [Test]
    public async Task SetCultureAsync_AfterSwitch_CapturedContextReadsOldValueAndNewContextReadsNewValueAsync() {
        // 探針：CurrentUICulture 隨 ExecutionContext 流動，切換前擷取的內容仍讀到舊值；
        // 經 DesktopKitStringLocalizer 的查詢以程序層級的 DesktopKitLocalization.UICulture 為準，不受流動內容影響。
        UICultureService service = new(store, SystemCulture);
        IStringLocalizer localizer = new DesktopKitStringLocalizer<CoreTextResources>();
        CultureInfo.CurrentUICulture = SystemCulture;
        ExecutionContext captured = ExecutionContext.Capture()!;

        await service.SetCultureAsync(English);

        string? cultureInCapturedContext = null;
        string? localizedInCapturedContext = null;
        ExecutionContext.Run(captured, _ => {
            cultureInCapturedContext = CultureInfo.CurrentUICulture.Name;
            localizedInCapturedContext = localizer["PromptTexts.Confirm"].Value;
        }, null);
        TestContext.Out.WriteLine($"CurrentUICulture in captured context: {cultureInCapturedContext}");

        using (Assert.EnterMultipleScope()) {
            Assert.That(cultureInCapturedContext, Is.EqualTo("zh-TW"));
            Assert.That(localizedInCapturedContext, Is.EqualTo("OK"));
            Assert.That(localizer["PromptTexts.Confirm"].Value, Is.EqualTo("OK"));
        }
    }

    [Test]
    public async Task SetCultureAsync_SetInsideAsyncMethod_DoesNotLeakCurrentUICultureToCallerAsync() {
        // 探針：在 async 方法內直接設定 CurrentUICulture 於方法結束後還原，因此服務不以它為準。
        await SetCurrentUICultureInsideAsync(English);

        Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("zh-TW"));
    }

    private static async Task SetCurrentUICultureInsideAsync(CultureInfo culture) {
        await Task.Yield();
        CultureInfo.CurrentUICulture = culture;
    }
}
