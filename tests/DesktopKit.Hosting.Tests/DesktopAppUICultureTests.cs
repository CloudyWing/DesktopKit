using System.Globalization;
using System.IO;
using System.Text;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests;

[TestFixture]
internal sealed class DesktopAppUICultureTests {
    private static readonly CultureInfo SystemCulture = CultureInfo.GetCultureInfo("zh-TW");

    private CultureInfo originalUICulture = null!;
    private CultureInfo originalCulture = null!;
    private CultureInfo? originalDefaultUICulture;
    private CultureInfo? originalDefaultCulture;
    private string workDirectory = null!;

    [SetUp]
    public void SetUp() {
        originalUICulture = CultureInfo.CurrentUICulture;
        originalCulture = CultureInfo.CurrentCulture;
        originalDefaultUICulture = CultureInfo.DefaultThreadCurrentUICulture;
        originalDefaultCulture = CultureInfo.DefaultThreadCurrentCulture;
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
    }

    [TearDown]
    public void TearDown() {
        CultureInfo.CurrentUICulture = originalUICulture;
        CultureInfo.CurrentCulture = originalCulture;
        CultureInfo.DefaultThreadCurrentUICulture = originalDefaultUICulture;
        CultureInfo.DefaultThreadCurrentCulture = originalDefaultCulture;
        Directory.Delete(workDirectory, true);
    }

    [Test]
    public void ApplyUICulture_CultureSet_SetsUICultureAndDefaultThreadUICultureOnly() {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        CultureInfo.DefaultThreadCurrentCulture = null;
        DesktopAppOptions options = CreateOptions();
        options.UICulture = CultureInfo.GetCultureInfo("en-US");

        Apply(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("en-US"));
            Assert.That(CultureInfo.DefaultThreadCurrentUICulture?.Name, Is.EqualTo("en-US"));
            Assert.That(DesktopKitLocalization.UICulture?.Name, Is.EqualTo("en-US"));
            Assert.That(CultureInfo.CurrentCulture.Name, Is.EqualTo("de-DE"));
            Assert.That(CultureInfo.DefaultThreadCurrentCulture, Is.Null);
        }
    }

    [Test]
    public void ApplyUICulture_CultureNull_DoesNotChangeAnyCulture() {
        CultureInfo.DefaultThreadCurrentUICulture = null;
        DesktopAppOptions options = CreateOptions();

        Apply(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(CultureInfo.DefaultThreadCurrentUICulture, Is.Null);
            Assert.That(DesktopKitLocalization.UICulture, Is.Null);
            Assert.That(CultureInfo.CurrentCulture, Is.EqualTo(originalCulture));
        }
    }

    [Test]
    public void ApplyUICulture_CultureSet_NewThreadInheritsDefaultUICulture() {
        DesktopAppOptions options = CreateOptions();
        options.UICulture = CultureInfo.GetCultureInfo("en-US");

        Apply(options);
        string? threadCultureName = null;
        Thread thread = new(() => threadCultureName = CultureInfo.CurrentUICulture.Name);
        thread.Start();
        thread.Join();

        Assert.That(threadCultureName, Is.EqualTo("en-US"));
    }

    [Test]
    public void ApplyUICulture_SavedValueAndOption_SavedValueWins() {
        SaveCulture("{ \"Culture\": \"ja-JP\" }");
        DesktopAppOptions options = CreateOptions();
        options.UICulture = CultureInfo.GetCultureInfo("en-US");

        UICultureService service = Apply(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("ja-JP"));
            Assert.That(DesktopKitLocalization.UICulture?.Name, Is.EqualTo("ja-JP"));
            Assert.That(service.SelectedCulture?.Name, Is.EqualTo("ja-JP"));
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("ja-JP"));
        }
    }

    [Test]
    public void ApplyUICulture_SavedValueWithoutOption_AppliesSavedValue() {
        SaveCulture("{ \"Culture\": \"en-US\" }");

        Apply(CreateOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("en-US"));
            Assert.That(CultureInfo.DefaultThreadCurrentUICulture?.Name, Is.EqualTo("en-US"));
        }
    }

    [TestCase("{ not json")]
    [TestCase("{ \"Culture\": \"not a culture!!\" }")]
    public void ApplyUICulture_CorruptSavedFile_FallsBackToOptionAndKeepsFile(string content) {
        SaveCulture(content);
        DesktopAppOptions options = CreateOptions();
        options.UICulture = CultureInfo.GetCultureInfo("en-US");

        UICultureService service = Apply(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("en-US"));
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("en-US"));
            Assert.That(File.ReadAllText(Path.Combine(workDirectory, "ui-culture.json")), Is.EqualTo(content));
        }
    }

    [Test]
    public void ApplyUICulture_CorruptSavedFileWithLogger_WritesWarningToLogger() {
        SaveCulture("{ not json");
        ListLogger<UICultureService> logger = new();

        DesktopApp.ApplyUICulture(CreateOptions(), NoPackageIdentity.Instance, TestSupportEnvironment.Disabled, SystemCulture, logger);

        Assert.That(logger.Of(LogLevel.Warning), Is.Not.Empty);
    }

    [Test]
    public async Task ApplyUICulture_UserFollowsSystemAfterOption_ReturnsToSystemCultureAsync() {
        DesktopAppOptions options = CreateOptions();
        options.UICulture = CultureInfo.GetCultureInfo("en-US");
        UICultureService service = Apply(options);
        await service.SetCultureAsync(CultureInfo.GetCultureInfo("ja-JP"));

        await service.SetCultureAsync(null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("zh-TW"));
        }
    }

    [Test]
    public async Task ApplyUICulture_FollowSystemWhileOptionSet_UsesSystemCultureAfterRestartAsync() {
        DesktopAppOptions options = CreateOptions();
        options.UICulture = CultureInfo.GetCultureInfo("en-US");
        await Apply(options).SetCultureAsync(null);

        CultureInfo.CurrentUICulture = SystemCulture;
        UICultureService restarted = Apply(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(restarted.SelectedCulture, Is.Null);
            Assert.That(restarted.EffectiveCulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(DesktopKitLocalization.UICulture?.Name, Is.EqualTo("zh-TW"));
            Assert.That(File.ReadAllText(Path.Combine(workDirectory, "ui-culture.json")), Does.Contain("null"));
        }
    }

    [Test]
    public void ApplyUICulture_SavedFollowSystemAndOptionSet_UsesSystemCulture() {
        SaveCulture("{ \"Culture\": null }");
        DesktopAppOptions options = CreateOptions();
        options.UICulture = CultureInfo.GetCultureInfo("en-US");

        UICultureService service = Apply(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("zh-TW"));
            Assert.That(CultureInfo.CurrentUICulture.Name, Is.EqualTo("zh-TW"));
        }
    }

    [Test]
    public void ApplyUICulture_NeverChosenAndOptionSet_UsesOptionCulture() {
        DesktopAppOptions options = CreateOptions();
        options.UICulture = CultureInfo.GetCultureInfo("en-US");

        UICultureService service = Apply(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.SelectedCulture, Is.Null);
            Assert.That(service.EffectiveCulture.Name, Is.EqualTo("en-US"));
        }
    }

    private UICultureService Apply(DesktopAppOptions options) {
        return DesktopApp.ApplyUICulture(options, NoPackageIdentity.Instance, TestSupportEnvironment.Disabled, SystemCulture);
    }

    private void SaveCulture(string content) {
        File.WriteAllBytes(Path.Combine(workDirectory, "ui-culture.json"), Encoding.UTF8.GetBytes(content));
    }

    private DesktopAppOptions CreateOptions() {
        return new DesktopAppOptions {
            AppId = "Test.UICulture",
            RootComponentType = typeof(object),
            ConfigureDataDirectory = directory => directory.RootOverride = workDirectory
        };
    }
}
