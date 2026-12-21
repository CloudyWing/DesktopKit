using Bunit;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Theme;

[TestFixture]
public sealed class ThemeModeMenuTests : ComponentTestFixture {
    private IThemePreferenceStore store = null!;
    private ThemeService service = null!;
    private IRenderedComponent<MudPopoverProvider> provider = null!;

    [SetUp]
    public void SetUpStore() {
        store = Substitute.For<IThemePreferenceStore>();
        store.Load().Returns(ThemeMode.System);
        store.SaveAsync(Arg.Any<ThemeMode>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
    }

    [TestCase(ThemeMode.System, "主題：跟隨系統")]
    [TestCase(ThemeMode.Light, "主題：淺色")]
    [TestCase(ThemeMode.Dark, "主題：深色")]
    public void Render_Mode_ButtonNameIncludesModeText(ThemeMode initial, string expectedName) {
        IRenderedComponent<ThemeModeMenu> cut = RenderMenu(initial);

        Assert.That(cut.HasButton(expectedName), Is.True);
    }

    [Test]
    public void Render_Button_HasThemeMenuClassAndTitleEqualsAccessibleName() {
        IRenderedComponent<ThemeModeMenu> cut = RenderMenu();

        AngleSharp.Dom.IElement button = cut.FindButton("主題：跟隨系統");

        using (Assert.EnterMultipleScope()) {
            Assert.That(button.ClassList, Does.Contain("dk-theme-menu"));
            Assert.That(button.GetAttribute("title"), Is.EqualTo("主題：跟隨系統"));
            Assert.That(button.GetAttribute("aria-label"), Is.EqualTo("主題：跟隨系統"));
        }
    }

    [Test]
    public void Render_CustomLabelFormat_UsesItAsButtonName() {
        IRenderedComponent<ThemeModeMenu> cut = RenderMenu(ThemeMode.Dark, "Theme: {0}");

        Assert.That(cut.HasButton("Theme: 深色"), Is.True);
    }

    [TestCase(ThemeMode.System, "跟隨系統")]
    [TestCase(ThemeMode.Light, "淺色")]
    [TestCase(ThemeMode.Dark, "深色")]
    public void OpenMenu_Always_ListsThreeItemsInOrderWithCheckOnCurrent(ThemeMode initial, string currentText) {
        IRenderedComponent<ThemeModeMenu> cut = RenderMenu(initial);

        cut.OpenMenu($"主題：{currentText}");

        using (Assert.EnterMultipleScope()) {
            Assert.That(provider.GetMenuItemTexts(), Is.EqualTo(new[] { "跟隨系統", "淺色", "深色" }));
            Assert.That(provider.FindMenuItem(currentText).IsPressed(), Is.True);
            Assert.That(provider.FindMenuItem(currentText).GetAttribute("role"), Is.EqualTo("menuitemradio"));
            Assert.That(provider.FindMenuItem(currentText).QuerySelector("svg"), Is.Not.Null);
            foreach (string other in new[] { "跟隨系統", "淺色", "深色" }.Where(text => text != currentText)) {
                Assert.That(provider.FindMenuItem(other).IsPressed(), Is.False);
                Assert.That(provider.FindMenuItem(other).GetAttribute("aria-checked"), Is.EqualTo("false"));
            }
        }
    }

    [Test]
    public void ClickItem_DifferentMode_SavesOnceAndClosesMenu() {
        IRenderedComponent<ThemeModeMenu> cut = RenderMenu(ThemeMode.System);
        cut.OpenMenu("主題：跟隨系統");

        provider.FindMenuItem("深色").Click();

        cut.WaitForState(() => cut.HasButton("主題：深色"));
        provider.WaitForState(() => provider.FindAll("[role^=menuitem]").Count == 0);
        using (Assert.EnterMultipleScope()) {
            Assert.That(service.Mode, Is.EqualTo(ThemeMode.Dark));
            Assert.That(provider.FindAll("[role^=menuitem]"), Is.Empty);
        }
        store.Received(1).SaveAsync(ThemeMode.Dark, Arg.Any<CancellationToken>());
    }

    private IRenderedComponent<ThemeModeMenu> RenderMenu(ThemeMode initial = ThemeMode.System, string? labelFormat = null) {
        store.Load().Returns(initial);
        service = new ThemeService(store);
        Context.Services.AddSingleton(service);
        provider = Context.Render<MudPopoverProvider>();

        return Context.Render<ThemeModeMenu>(parameters => {
            if (labelFormat is not null) {
                parameters.Add(p => p.LabelFormat, labelFormat);
            }
        });
    }
}
