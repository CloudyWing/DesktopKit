using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Localization.ThirdLanguage;
using CloudyWing.DesktopKit.Updates;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Localization;

[TestFixture]
[SetUICulture("zh-TW")]
public sealed class ThirdLanguageOtherCultureTests {
    [SetUp]
    public void RegisterAppResources() {
        DesktopKitLocalization.ResetResourceSourcesForTesting();
        DesktopKitLocalization.AddResourceSource(typeof(ThirdLanguageTextResources));
    }

    [TearDown]
    public void ResetAppResources() {
        DesktopKitLocalization.ResetResourceSourcesForTesting();
    }

    [Test]
    public void BuiltInTexts_TraditionalChineseWithJapaneseOnlyAppSource_StayTraditionalChinese() {
        IReadOnlyList<DiagnosticItem> items = DiagnosticInfo.CreateDefault("1.2.3", @"C:\Data\logs");

        using (Assert.EnterMultipleScope()) {
            Assert.That(PromptTexts.Confirm, Is.EqualTo("確定"));
            Assert.That(items.Select(item => item.Label), Is.EqualTo(new[] { "版本", "作業系統", ".NET 版本", "記錄資料夾" }));
            Assert.That(UpdateMessages.CheckFailed, Is.Not.EqualTo("更新を確認できませんでした。"));
        }
    }

    [Test]
    public void ResetResourceSourcesForTesting_AfterRegistration_ClearsSources() {
        Assert.That(DesktopKitLocalization.ResourceSources, Has.Count.EqualTo(1));

        DesktopKitLocalization.ResetResourceSourcesForTesting();

        Assert.That(DesktopKitLocalization.ResourceSources, Is.Empty);
    }
}
