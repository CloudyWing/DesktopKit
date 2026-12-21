using Bunit;
using Bunit.TestDoubles;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Shell;

[TestFixture]
public sealed class AppShellTests : ComponentTestFixture {
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    [SetUp]
    public void SetUp() {
        Context.Services.AddDesktopKitPrompts();
    }

    [Test]
    public void Navigate_ToExistingRoute_ShowsPageContentInsideDefaultLayout() {
        IRenderedComponent<AppShell> shell = RenderShell();
        BunitNavigationManager navigation = Context.Services.GetRequiredService<BunitNavigationManager>();

        navigation.NavigateTo("/shell-test");
        shell.WaitForState(() => shell.Markup.Contains("shell test page"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(shell.Find(".test-layout .test-page").TextContent, Is.EqualTo("shell test page"));
            Assert.That(shell.Markup, Does.Not.Contain("找不到這個頁面。"));
        }
    }

    [Test]
    public void Render_UnknownRoute_ShowsCustomNotFoundInsideDefaultLayout() {
        IRenderedComponent<AppShell> shell = RenderShell(notFound: builder => builder.AddMarkupContent(0, "<span class=\"custom-missing\">custom missing</span>"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(shell.Find(".test-layout .custom-missing").TextContent, Is.EqualTo("custom missing"));
            Assert.That(shell.Markup, Does.Not.Contain("shell test page"));
            Assert.That(shell.Markup, Does.Not.Contain("找不到這個頁面。"));
        }
    }

    [Test]
    public void Render_UnknownRouteWithoutNotFound_ShowsDefaultTextInsideDefaultLayout() {
        IRenderedComponent<AppShell> shell = RenderShell();

        Assert.That(shell.Find(".test-layout").TextContent, Does.Contain("找不到這個頁面。"));
    }

    [Test]
    public void Navigate_ToUnknownRouteAfterPage_RemovesPageContent() {
        IRenderedComponent<AppShell> shell = RenderShell();
        BunitNavigationManager navigation = Context.Services.GetRequiredService<BunitNavigationManager>();
        navigation.NavigateTo("/shell-test");
        shell.WaitForState(() => shell.Markup.Contains("shell test page"));

        navigation.NavigateTo("/does-not-exist");
        shell.WaitForState(() => !shell.Markup.Contains("shell test page"));

        Assert.That(shell.Markup, Does.Contain("找不到這個頁面。"));
    }

    [Test]
    public void Render_Shell_ContainsProvidersAndPromptBridge() {
        IRenderedComponent<AppShell> shell = RenderShell();

        using (Assert.EnterMultipleScope()) {
            Assert.That(shell.FindComponents<MudPopoverProvider>(), Has.Count.EqualTo(1));
            Assert.That(shell.FindComponents<MudDialogProvider>(), Has.Count.EqualTo(1));
            Assert.That(shell.FindComponents<MudSnackbarProvider>(), Has.Count.EqualTo(1));
            Assert.That(shell.FindComponents<PromptBridge>(), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void Render_Shell_DoesNotContainHeadOutletOrThemeProvider() {
        IRenderedComponent<AppShell> shell = RenderShell();

        using (Assert.EnterMultipleScope()) {
            Assert.That(shell.FindComponents<HeadOutlet>(), Is.Empty);
            Assert.That(shell.FindComponents<MudThemeProvider>(), Is.Empty);
            Assert.That(shell.FindComponents<DesktopKitThemeProvider>(), Is.Empty);
        }
    }

    [Test]
    public async Task ConfirmAsync_InsideShell_ShowsDialogAndReturnsResultAsync() {
        IRenderedComponent<AppShell> shell = RenderShell();
        IPromptService prompts = Context.Services.GetRequiredService<IPromptService>();

        Task<bool> pending = prompts.ConfirmAsync("標題", "訊息", new ConfirmOptions { ConfirmText = "刪除", CancelText = "保留" });
        shell.WaitForState(() => shell.HasButton("刪除"));
        shell.FindButton("刪除").Click();
        bool result = await pending.WaitAsync(WaitLimit);

        Assert.That(result, Is.True);
    }

    [Test]
    public void Render_NullAppAssembly_ThrowsArgumentNullException() {
        Assert.Catch<ArgumentNullException>(() => Context.Render<AppShell>());
    }

    [Test]
    public void Render_WithoutDefaultLayoutAndAdditionalAssemblies_ShowsPageWithoutLayout() {
        IRenderedComponent<AppShell> shell = Context.Render<AppShell>(parameters => parameters
            .Add(component => component.AppAssembly, typeof(TestPage).Assembly)
        );
        BunitNavigationManager navigation = Context.Services.GetRequiredService<BunitNavigationManager>();

        navigation.NavigateTo("/shell-test");
        shell.WaitForState(() => shell.Markup.Contains("shell test page"));

        Assert.That(shell.FindAll(".test-layout"), Is.Empty);
    }

    private IRenderedComponent<AppShell> RenderShell(RenderFragment? notFound = null) {
        return Context.Render<AppShell>(parameters => {
            parameters
                .Add(component => component.AppAssembly, typeof(TestPage).Assembly)
                .Add(component => component.DefaultLayout, typeof(TestLayout));
            if (notFound is not null) {
                parameters.Add(component => component.NotFound, notFound);
            }
        });
    }
}
