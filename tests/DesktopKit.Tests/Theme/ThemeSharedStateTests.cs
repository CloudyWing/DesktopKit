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
public sealed class ThemeSharedStateTests : ComponentTestFixture {
    private ThemeService service = null!;
    private IRenderedComponent<MudPopoverProvider> provider = null!;
    private IRenderedComponent<ThemeModeMenu> menu = null!;
    private IRenderedComponent<ThemeModeSelector> selector = null!;

    [SetUp]
    public void SetUpComponents() {
        IThemePreferenceStore store = Substitute.For<IThemePreferenceStore>();
        store.Load().Returns(ThemeMode.System);
        store.SaveAsync(Arg.Any<ThemeMode>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        service = new ThemeService(store);
        Context.Services.AddSingleton(service);
        provider = Context.Render<MudPopoverProvider>();
        menu = Context.Render<ThemeModeMenu>();
        selector = Context.Render<ThemeModeSelector>();
    }

    [Test]
    public void ClickMenuItem_Dark_SelectorShowsDark() {
        menu.OpenMenu("主題：跟隨系統");

        provider.FindMenuItem("深色").Click();

        selector.WaitForState(() => selector.FindToggleItem("深色").IsPressed());
        Assert.That(selector.FindToggleItem("深色").IsPressed(), Is.True);
    }

    [Test]
    public void ClickSelectorSystem_MenuShowsSystemAndModeStaysSystem() {
        selector.FindToggleItem("深色").Click();
        menu.WaitForState(() => menu.HasButton("主題：深色"));

        selector.FindToggleItem("跟隨系統").Click();

        menu.WaitForState(() => menu.HasButton("主題：跟隨系統"));
        using (Assert.EnterMultipleScope()) {
            Assert.That(menu.HasButton("主題：跟隨系統"), Is.True);
            Assert.That(service.Mode, Is.EqualTo(ThemeMode.System));
            Assert.That(selector.FindToggleItem("跟隨系統").IsPressed(), Is.True);
        }
    }
}
