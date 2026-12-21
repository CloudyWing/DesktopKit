using System.Globalization;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Tray;

[TestFixture]
public sealed class NotifyIconAdapterTests {
    private NotifyIconAdapter adapter = null!;

    [SetUp]
    public void SetUp() {
        adapter = new NotifyIconAdapter();
    }

    [TearDown]
    public void TearDown() {
        adapter.Dispose();
    }

    [Test]
    public void Create_NoAppTexts_UsesBuiltInTextsOfCurrentCulture() {
        adapter.Create("T", null, null, null);

        Assert.That(adapter.MenuTexts, Is.EqualTo(new[] { "開啟", "結束" }));
    }

    [Test]
    public void MenuOpening_AfterCultureSwitch_ShowsNewLanguage() {
        adapter.Create("T", null, null, null);

        DesktopKitLocalization.UICulture = CultureInfo.GetCultureInfo("en-US");
        string[] beforeOpening = [.. adapter.MenuTexts];
        adapter.RaiseMenuOpeningForTesting();

        using (Assert.EnterMultipleScope()) {
            Assert.That(beforeOpening, Is.EqualTo(new[] { "開啟", "結束" }));
            Assert.That(adapter.MenuTexts, Is.EqualTo(new[] { "Open", "Exit" }));
        }
    }

    [Test]
    public void MenuOpening_AppSpecifiedTexts_StayAfterCultureSwitch() {
        adapter.Create("T", null, "Show", "Quit");

        DesktopKitLocalization.UICulture = CultureInfo.GetCultureInfo("en-US");
        adapter.RaiseMenuOpeningForTesting();

        Assert.That(adapter.MenuTexts, Is.EqualTo(new[] { "Show", "Quit" }));
    }

    [Test]
    public void MenuOpening_OnlyOneTextSpecified_OtherFollowsCulture() {
        adapter.Create("T", null, "Show", null);

        DesktopKitLocalization.UICulture = CultureInfo.GetCultureInfo("en-US");
        adapter.RaiseMenuOpeningForTesting();

        Assert.That(adapter.MenuTexts, Is.EqualTo(new[] { "Show", "Exit" }));
    }
}
