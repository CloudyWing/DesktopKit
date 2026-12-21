using System.Globalization;
using Bunit;
using Bunit.TestDoubles;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Shell;

[TestFixture]
public sealed class AppShellCultureTests : ComponentTestFixture {
    private IUICultureService cultureService = null!;
    private CultureInfo effective = null!;

    [SetUp]
    public void SetUp() {
        Context.Services.AddDesktopKitPrompts();
        effective = CultureInfo.GetCultureInfo("zh-TW");
        cultureService = Substitute.For<IUICultureService>();
        cultureService.EffectiveCulture.Returns(_ => effective);
        CultureTestPage.InitializeCount = 0;
    }

    [Test]
    public void CultureChanged_WithService_RebuildsRouteSubtreeSoPageInitializesAgain() {
        Context.Services.AddSingleton(cultureService);
        IRenderedComponent<AppShell> shell = RenderShell();
        Context.Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/culture-test");
        shell.WaitForState(() => shell.Markup.Contains("culture test page"));
        int before = CultureTestPage.InitializeCount;

        effective = CultureInfo.GetCultureInfo("en-US");
        cultureService.CultureChanged += Raise.Event();
        shell.WaitForState(() => CultureTestPage.InitializeCount > before);

        using (Assert.EnterMultipleScope()) {
            Assert.That(before, Is.EqualTo(1));
            Assert.That(CultureTestPage.InitializeCount, Is.EqualTo(2));
            Assert.That(shell.Find(".culture-page").TextContent, Does.Contain("culture test page"));
        }
    }

    [Test]
    public void CultureChanged_PopoverAndDialogProviders_AreNotRebuilt() {
        Context.Services.AddSingleton(cultureService);
        IRenderedComponent<AppShell> shell = RenderShell();
        MudDialogProvider dialogProvider = shell.FindComponent<MudDialogProvider>().Instance;
        Context.Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/culture-test");
        shell.WaitForState(() => shell.Markup.Contains("culture test page"));

        effective = CultureInfo.GetCultureInfo("en-US");
        cultureService.CultureChanged += Raise.Event();
        shell.WaitForState(() => CultureTestPage.InitializeCount > 1);

        Assert.That(shell.FindComponent<MudDialogProvider>().Instance, Is.SameAs(dialogProvider));
    }

    [Test]
    public void CultureChanged_SameCultureNameRaised_StillRendersWithoutError() {
        Context.Services.AddSingleton(cultureService);
        IRenderedComponent<AppShell> shell = RenderShell();
        Context.Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/culture-test");
        shell.WaitForState(() => shell.Markup.Contains("culture test page"));

        cultureService.CultureChanged += Raise.Event();

        Assert.That(CultureTestPage.InitializeCount, Is.EqualTo(1));
    }

    [Test]
    public void Dispose_WithService_UnsubscribesFromCultureChanged() {
        Context.Services.AddSingleton(cultureService);
        IRenderedComponent<AppShell> shell = RenderShell();
        Context.Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/culture-test");
        shell.WaitForState(() => shell.Markup.Contains("culture test page"));

        shell.Instance.Dispose();
        effective = CultureInfo.GetCultureInfo("en-US");
        cultureService.CultureChanged += Raise.Event();

        Assert.That(CultureTestPage.InitializeCount, Is.EqualTo(1));
    }

    [Test]
    public void Render_WithoutService_BehavesAsBefore() {
        IRenderedComponent<AppShell> shell = RenderShell();
        Context.Services.GetRequiredService<BunitNavigationManager>().NavigateTo("/culture-test");
        shell.WaitForState(() => shell.Markup.Contains("culture test page"));

        Assert.That(CultureTestPage.InitializeCount, Is.EqualTo(1));
    }

    private IRenderedComponent<AppShell> RenderShell() {
        return Context.Render<AppShell>(parameters => parameters
            .Add(component => component.AppAssembly, typeof(CultureTestPage).Assembly)
            .Add(component => component.DefaultLayout, typeof(TestLayout))
        );
    }
}
