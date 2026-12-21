using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.ErrorScreen;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Shell;

[TestFixture]
public sealed class AppLayoutTests : ComponentTestFixture {
    private BusyCoordinator coordinator = null!;

    [SetUp]
    public void SetUp() {
        IThemePreferenceStore store = Substitute.For<IThemePreferenceStore>();
        store.Load().Returns(ThemeMode.System);
        coordinator = new BusyCoordinator();
        Context.Services.AddLogging();
        Context.Services.AddSingleton(new ThemeService(store));
        Context.Services.AddSingleton<IOperationTracker>(coordinator);
    }

    [Test]
    public void Render_NavItems_RendersNavLinksInOrderWithHrefAndIcon() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.NavItems, [
            new AppNavItem { Text = "設定", Href = "/settings", Icon = Icons.Material.Filled.Settings },
            new AppNavItem { Text = "關於", Href = "/about" }
        ]));

        IReadOnlyList<IElement> links = GetNavLinks(cut);
        using (Assert.EnterMultipleScope()) {
            Assert.That(links.Select(link => link.TextContent.Trim()), Is.EqualTo(["設定", "關於"]));
            Assert.That(links.Select(link => link.GetAttribute("href")), Is.EqualTo(["/settings", "/about"]));
            Assert.That(links[0].QuerySelector("svg"), Is.Not.Null);
            Assert.That(links[1].QuerySelector("svg"), Is.Null);
        }
    }

    [Test]
    public async Task Render_NavItemsWhileBusy_NoLinkDisabledAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");

        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.NavItems, [
            new AppNavItem { Text = "設定", Href = "/settings" },
            new AppNavItem { Text = "關於", Href = "/about" }
        ]));

        Assert.That(GetNavLinks(cut).Select(link => link.GetAttribute("tabindex")), Is.All.Not.EqualTo("-1"));
    }

    [Test]
    public void Render_NavItemDisabled_RendersDisabledLink() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.NavItems, [
            new AppNavItem { Text = "設定", Href = "/settings" },
            new AppNavItem { Text = "關於", Href = "/about", Disabled = true }
        ]));

        IReadOnlyList<IElement> links = GetNavLinks(cut);
        using (Assert.EnterMultipleScope()) {
            Assert.That(links[0].GetAttribute("tabindex"), Is.Not.EqualTo("-1"));
            Assert.That(links[1].GetAttribute("tabindex"), Is.EqualTo("-1"));
        }
    }

    [Test]
    public void Render_NavItemsNull_RendersNoLinks() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.NavItems, null!));

        Assert.That(GetNavLinks(cut), Is.Empty);
    }

    [Test]
    public void Render_Title_RendersInAppTitle() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.Title, "DesktopKit Sample"));

        Assert.That(cut.Find(".app-title").TextContent, Is.EqualTo("DesktopKit Sample"));
    }

    [Test]
    public void Render_Always_HasNavToggleButtonWithAccessibleName() {
        IRenderedComponent<AppLayout> cut = RenderLayout();

        IElement button = cut.FindButton("開啟或關閉導覽");

        Assert.That(button.GetAttribute("title"), Is.EqualTo("開啟或關閉導覽"));
    }

    [Test]
    public async Task Render_AppBarContent_RendersInsideAppBarBeforeBusyIndicatorAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");

        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters
            .Add(p => p.AppBarContent, Marker("marker-appbar"))
            .Add(p => p.UpdateIndicator, Marker("marker-update"))
        );

        Assert.That(GetActionOrder(cut), Is.EqualTo(["marker-appbar", "dk-busy-indicator", "marker-update", "dk-theme-menu"]));
    }

    [Test]
    public async Task Render_UpdateIndicator_RendersBetweenBusyIndicatorAndThemeMenuAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");

        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.UpdateIndicator, Marker("marker-update")));

        Assert.That(GetActionOrder(cut), Is.EqualTo(["dk-busy-indicator", "marker-update", "dk-theme-menu"]));
    }

    [Test]
    public void Render_Version_ShowsFooterButtonWithAccessibleName() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters
            .Add(p => p.Version, "2.4.0")
            .Add(p => p.AboutHref, "/about")
        );

        IElement button = cut.FindButton("版本 v2.4.0，前往關於");

        using (Assert.EnterMultipleScope()) {
            Assert.That(button.TextContent.Trim(), Is.EqualTo("v2.4.0"));
            Assert.That(cut.Find(".dk-drawer-footer"), Is.Not.Null);
        }
    }

    [Test]
    public void ClickVersion_NavigatesToAboutHref() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters
            .Add(p => p.Version, "2.4.0")
            .Add(p => p.AboutHref, "/about")
        );

        cut.FindButton("版本 v2.4.0，前往關於").Click();

        Assert.That(Context.Services.GetRequiredService<BunitNavigationManager>().Uri, Does.EndWith("/about"));
    }

    [Test]
    public void Render_VersionWithoutAboutHref_ShowsTextWithoutButton() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.Version, "2.4.0"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-drawer-footer").TextContent.Trim(), Is.EqualTo("v2.4.0"));
            Assert.That(cut.Find(".dk-drawer-footer").QuerySelector("button"), Is.Null);
        }
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void Render_VersionNull_NoFooter(string? version) {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.Version, version));

        Assert.That(cut.FindAll(".dk-drawer-footer"), Is.Empty);
    }

    [Test]
    public void Render_ShowThemeMenuFalse_NoThemeMenu() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.ShowThemeMenu, false));

        Assert.That(cut.FindComponents<ThemeModeMenu>(), Is.Empty);
    }

    [Test]
    public void Render_Default_ShowsThemeMenu() {
        IRenderedComponent<AppLayout> cut = RenderLayout();

        Assert.That(cut.FindComponents<ThemeModeMenu>(), Has.Count.EqualTo(1));
    }

    [Test]
    public void Render_ShowBusyIndicatorFalse_NoBusyIndicator() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.ShowBusyIndicator, false));

        Assert.That(cut.FindComponents<BusyIndicator>(), Is.Empty);
    }

    [Test]
    public void Render_Default_ShowsBusyIndicatorComponent() {
        IRenderedComponent<AppLayout> cut = RenderLayout();

        Assert.That(cut.FindComponents<BusyIndicator>(), Has.Count.EqualTo(1));
    }

    [Test]
    public void Render_Default_WrapsChildContentInPageErrorBoundary() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters.Add(p => p.ChildContent, Marker("page-content")));

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindComponents<PageErrorBoundary>(), Has.Count.EqualTo(1));
            Assert.That(cut.Find(".main-content .page-container .page-content"), Is.Not.Null);
        }
    }

    [Test]
    public void Render_WrapInErrorBoundaryFalse_NoBoundary() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters
            .Add(p => p.WrapInErrorBoundary, false)
            .Add(p => p.ChildContent, Marker("page-content"))
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindComponents<PageErrorBoundary>(), Is.Empty);
            Assert.That(cut.Find(".main-content .page-content"), Is.Not.Null);
        }
    }

    [Test]
    public void Render_ChildThrows_ShowsErrorScreenInsideMainContent() {
        IRenderedComponent<AppLayout> cut = RenderLayout(parameters => parameters
            .Add(p => p.Title, "DesktopKit Sample")
            .Add(p => p.ChildContent, builder => {
                builder.OpenComponent<ThrowingComponent>(0);
                builder.AddComponentParameter(1, nameof(ThrowingComponent.ShouldThrow), (Func<bool>)(() => true));
                builder.CloseComponent();
            })
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".main-content").TextContent, Does.Contain("這個畫面發生錯誤"));
            Assert.That(cut.Find(".app-title").TextContent, Is.EqualTo("DesktopKit Sample"));
            Assert.That(cut.FindComponents<ThemeModeMenu>(), Has.Count.EqualTo(1));
        }
    }

    private static IReadOnlyList<IElement> GetNavLinks(IRenderedComponent<AppLayout> cut) {
        return cut.FindAll(".navigation-menu a");
    }

    private static IReadOnlyList<string> GetActionOrder(IRenderedComponent<AppLayout> cut) {
        string[] known = ["marker-appbar", "dk-busy-indicator", "marker-update", "dk-theme-menu"];
        return cut.Find(".dk-appbar-actions")
            .QuerySelectorAll("*")
            .Select(element => known.FirstOrDefault(name => element.ClassList.Contains(name)))
            .OfType<string>()
            .ToList();
    }

    private static RenderFragment Marker(string className) {
        return builder => builder.AddMarkupContent(0, $"<span class=\"{className}\">x</span>");
    }

    private IRenderedComponent<AppLayout> RenderLayout(Action<ComponentParameterCollectionBuilder<AppLayout>>? configure = null) {
        return Context.Render<AppLayout>(parameters => configure?.Invoke(parameters));
    }
}
