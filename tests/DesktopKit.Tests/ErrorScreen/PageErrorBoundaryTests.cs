using Bunit;
using Bunit.TestDoubles;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Shell;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.ErrorScreen;

[TestFixture]
public sealed class PageErrorBoundaryTests : ComponentTestFixture {
    private ListLogger<PageErrorBoundary> logger = null!;

    [SetUp]
    public void SetUp() {
        logger = new ListLogger<PageErrorBoundary>();
        Context.Services.AddSingleton<ILogger<PageErrorBoundary>>(logger);
        Context.Services.AddDesktopKitPrompts();
    }

    [Test]
    public void Render_ChildDoesNotThrow_ShowsChildContent() {
        IRenderedComponent<PageErrorBoundary> boundary = RenderBoundary(() => false);

        using (Assert.EnterMultipleScope()) {
            Assert.That(boundary.Find(".throwing-content").TextContent, Is.EqualTo("child content"));
            Assert.That(boundary.Markup, Does.Not.Contain("這個畫面發生錯誤"));
            Assert.That(logger.Entries, Is.Empty);
        }
    }

    [Test]
    public void Render_ChildThrows_ShowsErrorScreenWithRetryAndLogsExceptionOnce() {
        IRenderedComponent<PageErrorBoundary> boundary = RenderBoundary(() => true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(boundary.Markup, Does.Contain("這個畫面發生錯誤"));
            Assert.That(boundary.HasButton("重試"), Is.True);
            Assert.That(boundary.FindAll(".throwing-content"), Is.Empty);
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
            Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Error));
            Assert.That(logger.Entries[0].EventId.Id, Is.EqualTo(3101));
            Assert.That(logger.Entries[0].Exception, Is.InstanceOf<InvalidOperationException>().With.Message.EqualTo("secret-detail"));
        }
    }

    [Test]
    public void Render_ChildThrows_ErrorScreenDoesNotShowExceptionDetails() {
        IRenderedComponent<PageErrorBoundary> boundary = RenderBoundary(() => true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(boundary.Markup, Does.Not.Contain("secret-detail"));
            Assert.That(boundary.Markup, Does.Not.Contain("InvalidOperationException"));
            Assert.That(boundary.Markup, Does.Not.Contain("StackTrace"));
            Assert.That(boundary.Markup, Does.Not.Contain(" at "));
        }
    }

    [Test]
    public void Retry_AfterChildStopsThrowing_ShowsChildContentAndHidesErrorScreen() {
        bool shouldThrow = true;
        IRenderedComponent<PageErrorBoundary> boundary = RenderBoundary(() => shouldThrow);
        shouldThrow = false;

        boundary.FindButton("重試").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(boundary.Find(".throwing-content").TextContent, Is.EqualTo("child content"));
            Assert.That(boundary.Markup, Does.Not.Contain("這個畫面發生錯誤"));
        }
    }

    [Test]
    public void Retry_ChildStillThrows_ShowsErrorScreenAgainAndLogsTwice() {
        IRenderedComponent<PageErrorBoundary> boundary = RenderBoundary(() => true);

        boundary.FindButton("重試").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(boundary.Markup, Does.Contain("這個畫面發生錯誤"));
            Assert.That(boundary.FindAll(".throwing-content"), Is.Empty);
            Assert.That(logger.Entries, Has.Count.EqualTo(2));
        }
    }

    [Test]
    public void Navigate_WhileInErrorState_ResetsAndShowsChildContent() {
        bool shouldThrow = true;
        IRenderedComponent<PageErrorBoundary> boundary = RenderBoundary(() => shouldThrow);
        shouldThrow = false;
        BunitNavigationManager navigation = Context.Services.GetRequiredService<BunitNavigationManager>();

        navigation.NavigateTo("/somewhere-else");
        boundary.WaitForState(() => boundary.FindAll(".throwing-content").Count == 1);

        Assert.That(boundary.Markup, Does.Not.Contain("這個畫面發生錯誤"));
    }

    [Test]
    public void Navigate_WhileNotInErrorState_DoesNotRerenderChild() {
        int renders = 0;
        IRenderedComponent<PageErrorBoundary> boundary = RenderBoundary(() => false, () => renders++);
        int before = renders;
        BunitNavigationManager navigation = Context.Services.GetRequiredService<BunitNavigationManager>();

        navigation.NavigateTo("/somewhere-else");

        using (Assert.EnterMultipleScope()) {
            Assert.That(renders, Is.EqualTo(before));
            Assert.That(boundary.FindAll(".throwing-content"), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void ShellWithBoundaryLayout_NavigateFromThrowingPageToNormalPage_ShowsNormalPageAndLogsOnce() {
        IRenderedComponent<AppShell> shell = Context.Render<AppShell>(parameters => parameters
            .Add(component => component.AppAssembly, typeof(ThrowingPage).Assembly)
            .Add(component => component.DefaultLayout, typeof(BoundaryLayout))
        );
        BunitNavigationManager navigation = Context.Services.GetRequiredService<BunitNavigationManager>();

        navigation.NavigateTo("/throwing-page");
        shell.WaitForState(() => shell.Markup.Contains("這個畫面發生錯誤"));
        int logsAfterError = logger.Entries.Count;
        navigation.NavigateTo("/shell-test");
        shell.WaitForState(() => shell.Markup.Contains("shell test page"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(logsAfterError, Is.EqualTo(1));
            Assert.That(shell.Markup, Does.Not.Contain("這個畫面發生錯誤"));
            Assert.That(shell.Find(".boundary-layout .test-page").TextContent, Is.EqualTo("shell test page"));
            Assert.That(logger.Entries, Has.Count.EqualTo(1));
        }
    }

    private IRenderedComponent<PageErrorBoundary> RenderBoundary(Func<bool> shouldThrow, Action? rendered = null) {
        return Context.Render<PageErrorBoundary>(parameters => parameters
            .AddChildContent<ThrowingComponent>(child => child
                .Add(component => component.ShouldThrow, shouldThrow)
                .Add(component => component.Rendered, rendered)
            )
        );
    }
}
