using System.Globalization;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Localization.NeutralOverride;
using CloudyWing.DesktopKit.Tests.Localization.SameCulture;
using Microsoft.Extensions.Localization;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Localization;

[TestFixture]
public sealed class DesktopKitStringLocalizerTests {
    private const string ConfirmKey = "PromptTexts.Confirm";

    private CultureInfo originalUICulture = null!;

    [SetUp]
    public void SetUp() {
        originalUICulture = CultureInfo.CurrentUICulture;
        DesktopKitLocalization.ResetResourceSourcesForTesting();
    }

    [TearDown]
    public void TearDown() {
        CultureInfo.CurrentUICulture = originalUICulture;
        DesktopKitLocalization.ResetResourceSourcesForTesting();
    }

    [TestCase("zh-TW")]
    [TestCase("zh-HK")]
    [TestCase("zh-MO")]
    [TestCase("zh-Hant")]
    [TestCase("zh-Hant-TW")]
    public void Indexer_TraditionalChineseCulture_ReturnsTraditionalChinese(string cultureName) {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);

        string value = CreateLocalizer()[ConfirmKey];

        Assert.That(value, Is.EqualTo("確定"));
    }

    [TestCase("zh")]
    [TestCase("zh-CN")]
    [TestCase("zh-SG")]
    [TestCase("zh-Hans")]
    [TestCase("en-US")]
    [TestCase("ja-JP")]
    [TestCase("fr-FR")]
    [TestCase("")]
    public void Indexer_OtherCulture_ReturnsEnglish(string cultureName) {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);

        string value = CreateLocalizer()[ConfirmKey];

        Assert.That(value, Is.EqualTo("OK"));
    }

    [TestCase("en-US")]
    [TestCase("fr-FR")]
    public void Indexer_NeutralOverrideSource_NeutralCultures_ReturnsAppNeutralValue(string cultureName) {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
        DesktopKitLocalization.AddResourceSource(typeof(NeutralOverrideTextResources));

        string value = CreateLocalizer()[ConfirmKey];

        Assert.That(value, Is.EqualTo("App neutral confirm"));
    }

    [Test]
    public void Indexer_NeutralOverrideSource_TraditionalChinese_KeepsBuiltInSpecificValue() {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-TW");
        DesktopKitLocalization.AddResourceSource(typeof(NeutralOverrideTextResources));

        string value = CreateLocalizer()[ConfirmKey];

        Assert.That(value, Is.EqualTo("確定"));
    }

    [Test]
    public void Indexer_SameCultureSource_AppSourceWinsOverBuiltIn() {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-TW");
        DesktopKitLocalization.AddResourceSource(typeof(SameCultureTextResources));

        LocalizedString localized = CreateLocalizer()[ConfirmKey];

        using (Assert.EnterMultipleScope()) {
            Assert.That(localized.Value, Is.EqualTo("App 確定"));
            Assert.That(localized.ResourceNotFound, Is.False);
            Assert.That(localized.SearchedLocation, Is.EqualTo(typeof(SameCultureTextResources).FullName));
        }
    }

    [Test]
    public void Indexer_SameCultureSource_OtherCulturesAreNotAffected() {
        DesktopKitLocalization.AddResourceSource(typeof(SameCultureTextResources));
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");

        string value = CreateLocalizer()[ConfirmKey];

        Assert.That(value, Is.EqualTo("OK"));
    }

    [Test]
    public void Indexer_UnknownKey_ReturnsKeyAndMarksNotFound() {
        LocalizedString localized = CreateLocalizer()["No.Such.Key"];

        using (Assert.EnterMultipleScope()) {
            Assert.That(localized.Value, Is.EqualTo("No.Such.Key"));
            Assert.That(localized.Name, Is.EqualTo("No.Such.Key"));
            Assert.That(localized.ResourceNotFound, Is.True);
        }
    }

    [Test]
    public void Indexer_SourceWithoutResources_DoesNotThrowAndFallsBackToBuiltIn() {
        DesktopKitLocalization.AddResourceSource(typeof(DesktopKitStringLocalizerTests));

        LocalizedString localized = CreateLocalizer()[ConfirmKey];

        using (Assert.EnterMultipleScope()) {
            Assert.That(localized.Value, Is.EqualTo("確定"));
            Assert.That(localized.ResourceNotFound, Is.False);
        }
    }

    [Test]
    public void Indexer_NullName_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => _ = CreateLocalizer()[null!]);
    }

    [Test]
    public void Indexer_WithArguments_FormatsWithCurrentCulture() {
        LocalizedString localized = CreateLocalizer()["Missing {0} of {1}", 3, 5];

        using (Assert.EnterMultipleScope()) {
            Assert.That(localized.Value, Is.EqualTo("Missing 3 of 5"));
            Assert.That(localized.ResourceNotFound, Is.True);
        }
    }

    [Test]
    public void Indexer_CultureChangesBetweenReads_ReadsCurrentCultureEachTime() {
        IStringLocalizer localizer = CreateLocalizer();

        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-TW");
        string chinese = localizer[ConfirmKey];
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        string english = localizer[ConfirmKey];

        using (Assert.EnterMultipleScope()) {
            Assert.That(chinese, Is.EqualTo("確定"));
            Assert.That(english, Is.EqualTo("OK"));
        }
    }

    [Test]
    public void GetAllStrings_IncludeParentCultures_ReturnsSpecificValueFirstWithoutDuplicates() {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-TW");

        List<LocalizedString> all = CreateLocalizer().GetAllStrings(includeParentCultures: true).ToList();

        using (Assert.EnterMultipleScope()) {
            Assert.That(all.Count(item => item.Name == ConfirmKey), Is.EqualTo(1));
            Assert.That(all.Single(item => item.Name == ConfirmKey).Value, Is.EqualTo("確定"));
        }
    }

    [Test]
    public void AddResourceSource_SameTypeTwice_KeepsSingleEntry() {
        DesktopKitLocalization.AddResourceSource(typeof(NeutralOverrideTextResources));
        DesktopKitLocalization.AddResourceSource(typeof(NeutralOverrideTextResources));

        Assert.That(DesktopKitLocalization.ResourceSources, Is.EqualTo(new[] { typeof(NeutralOverrideTextResources) }));
    }

    [Test]
    public void AddResourceSource_Null_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => DesktopKitLocalization.AddResourceSource(null!));
    }

    [Test]
    public void ResourceSources_AfterAdd_PreviousSnapshotIsNotChanged() {
        DesktopKitLocalization.AddResourceSource(typeof(NeutralOverrideTextResources));
        IReadOnlyList<Type> snapshot = DesktopKitLocalization.ResourceSources;

        DesktopKitLocalization.AddResourceSource(typeof(SameCultureTextResources));

        using (Assert.EnterMultipleScope()) {
            Assert.That(snapshot, Has.Count.EqualTo(1));
            Assert.That(DesktopKitLocalization.ResourceSources, Has.Count.EqualTo(2));
        }
    }

    [Test]
    public void ResetResourceSourcesForTesting_AfterAdd_ClearsSources() {
        DesktopKitLocalization.AddResourceSource(typeof(NeutralOverrideTextResources));

        DesktopKitLocalization.ResetResourceSourcesForTesting();

        Assert.That(DesktopKitLocalization.ResourceSources, Is.Empty);
    }

    private static DesktopKitStringLocalizer<CoreTextResources> CreateLocalizer() {
        return new();
    }
}
