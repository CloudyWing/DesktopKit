using Bunit;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Updates.MudBlazor;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.UpdateComponents;

[TestFixture]
public sealed class UpdateReadyIndicatorTests : ComponentTestFixture {
    private IUpdateService service = null!;
    private ISnackbar snackbar = null!;

    [SetUp]
    public void SetUpService() {
        service = Substitute.For<IUpdateService>();
        Context.Services.AddSingleton(service);

        snackbar = Substitute.For<ISnackbar>();
        Context.Services.AddSingleton(snackbar);
    }

    [Test]
    public void Render_Ready_ShowsVersionText() {
        GivenReady("1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo("v1.2.3 可套用"));
            Assert.That(cut.HasButton("v1.2.3 可套用，前往設定"), Is.True);
        }
    }

    [Test]
    public void Render_Ready_TitleAndAriaLabelContainVisibleTextAndGoToSettings() {
        GivenReady("1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();

        AngleSharp.Dom.IElement button = cut.Find("button");
        using (Assert.EnterMultipleScope()) {
            Assert.That(button.GetAttribute("title"), Is.EqualTo("v1.2.3 可套用，前往設定"));
            Assert.That(button.GetAttribute("aria-label"), Is.EqualTo("v1.2.3 可套用，前往設定"));
            Assert.That(button.ClassList, Does.Contain("dk-update-indicator"));
        }
    }

    [Test]
    public void Render_Ready_IsOutlinedButtonWithIcon() {
        GivenReady("1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();

        AngleSharp.Dom.IElement button = cut.Find("button");
        using (Assert.EnterMultipleScope()) {
            Assert.That(button.ClassList, Does.Contain("mud-button-outlined"));
            Assert.That(button.ClassList, Does.Contain("mud-button-outlined-primary"));
            Assert.That(button.ClassList, Does.Contain("mud-button-outlined-size-small"));
            Assert.That(button.QuerySelector(".mud-button-icon-start svg"), Is.Not.Null);
        }
    }

    [Test]
    public void Render_Ready_IsNotTextVariant() {
        GivenReady("1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();

        Assert.That(cut.Find("button").ClassList, Does.Not.Contain("mud-button-text"));
    }

    [Test]
    public void Render_CustomFormats_UsesThem() {
        GivenReady("1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = Context.Render<UpdateReadyIndicator>(parameters => parameters
            .Add(p => p.Href, "/settings")
            .Add(p => p.LabelFormat, "更新 {0} 就緒")
            .Add(p => p.AriaLabelFormat, "{0}，開啟設定頁")
        );

        AngleSharp.Dom.IElement button = cut.Find("button");
        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo("更新 1.2.3 就緒"));
            Assert.That(button.GetAttribute("aria-label"), Is.EqualTo("更新 1.2.3 就緒，開啟設定頁"));
            Assert.That(button.GetAttribute("title"), Is.EqualTo("更新 1.2.3 就緒，開啟設定頁"));
        }
    }

    [Test]
    public void Render_VersionBlank_ShowsFallbackLabel() {
        service.State.Returns(new UpdateState {
            Phase = UpdatePhase.Ready,
            CurrentVersion = "1.0.0",
            DownloadPercent = 100
        });

        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo("可套用更新"));
            Assert.That(cut.Find("button").GetAttribute("aria-label"), Is.EqualTo("可套用更新，前往設定"));
        }
    }

    [Test]
    public void Click_Indicator_NavigatesToHref() {
        GivenReady("1.2.3");
        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();

        cut.Find("button").Click();

        NavigationManager navigation = Context.Services.GetRequiredService<NavigationManager>();
        Assert.That(navigation.Uri, Does.EndWith("/settings"));
    }

    [Test]
    public void Click_Indicator_DoesNotApplyOrShowSnackbar() {
        GivenReady("1.2.3");
        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();

        cut.Find("button").Click();

        using (Assert.EnterMultipleScope()) {
            service.DidNotReceiveWithAnyArgs().ApplyAndRestartAsync(default);
            Assert.That(
                snackbar.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ISnackbar.Add)),
                Is.Empty
            );
        }
    }

    [TestCase(UpdatePhase.NotInstalled)]
    [TestCase(UpdatePhase.Idle)]
    [TestCase(UpdatePhase.Checking)]
    [TestCase(UpdatePhase.UpToDate)]
    [TestCase(UpdatePhase.Available)]
    [TestCase(UpdatePhase.Downloading)]
    [TestCase(UpdatePhase.Applying)]
    [TestCase(UpdatePhase.Failed)]
    public void Render_NotReady_HasNoOutput(UpdatePhase phase) {
        service.State.Returns(new UpdateState {
            Phase = phase,
            CurrentVersion = "1.0.0",
            AvailableVersion = "1.2.3",
            DownloadPercent = 10
        });

        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();

        Assert.That(cut.FindAll("button"), Is.Empty);
        Assert.That(cut.GetVisibleText(), Is.Empty);
    }

    [Test]
    public void StateChanged_BecomesReady_ShowsIndicator() {
        service.State.Returns(new UpdateState {
            Phase = UpdatePhase.Downloading,
            CurrentVersion = "1.0.0",
            AvailableVersion = "1.2.3",
            DownloadPercent = 50
        });
        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();
        GivenReady("1.2.3");

        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);

        cut.WaitForState(() => cut.FindAll(".dk-update-indicator-label").Count == 1);
        Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo("v1.2.3 可套用"));
    }

    [Test]
    public void Dispose_Indicator_UnsubscribesFromStateChanged() {
        GivenReady("1.2.3");
        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();

        cut.Instance.Dispose();

        service.Received().StateChanged -= Arg.Any<EventHandler>();
    }

    [Test]
    public void StateChanged_AfterDispose_DoesNotRerender() {
        GivenReady("1.2.3");
        IRenderedComponent<UpdateReadyIndicator> cut = RenderIndicator();
        string markupBefore = cut.Markup;
        cut.Instance.Dispose();
        service.State.Returns(new UpdateState {
            Phase = UpdatePhase.Downloading,
            CurrentVersion = "1.0.0",
            AvailableVersion = "1.2.3",
            DownloadPercent = 50
        });

        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Markup, Is.EqualTo(markupBefore));
            Assert.That(cut.FindAll(".dk-update-indicator-label"), Has.Count.EqualTo(1));
        }
    }

    private void GivenReady(string version) {
        service.State.Returns(new UpdateState {
            Phase = UpdatePhase.Ready,
            CurrentVersion = "1.0.0",
            AvailableVersion = version,
            DownloadPercent = 100
        });
    }

    private IRenderedComponent<UpdateReadyIndicator> RenderIndicator() {
        return Context.Render<UpdateReadyIndicator>(parameters => parameters
            .Add(p => p.Href, "/settings")
        );
    }

    [Test]
    public void Render_ShowWhenAvailable_ShowsAvailableTextAndAccessibleName() {
        GivenPhase(UpdatePhase.Available, "1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = RenderAvailableIndicator();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo("v1.2.3 可更新"));
            Assert.That(cut.Find("button").GetAttribute("aria-label"), Is.EqualTo("v1.2.3 可更新，前往設定"));
        }
    }

    [Test]
    public void Render_AvailableWithCustomFormats_UsesAvailableFormatAndAriaLabelFormat() {
        GivenPhase(UpdatePhase.Available, "1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = RenderAvailableIndicator(parameters => parameters
            .Add(p => p.LabelFormat, "更新 {0} 就緒")
            .Add(p => p.AvailableLabelFormat, "發現 {0}")
            .Add(p => p.AriaLabelFormat, "{0}，開啟設定頁")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo("發現 1.2.3"));
            Assert.That(cut.Find("button").GetAttribute("title"), Is.EqualTo("發現 1.2.3，開啟設定頁"));
        }
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void Render_AvailableWithBlankVersion_ShowsFallbackLabel(string? version) {
        GivenPhase(UpdatePhase.Available, version);

        IRenderedComponent<UpdateReadyIndicator> cut = RenderAvailableIndicator(parameters => parameters
            .Add(p => p.AvailableLabelFormat, "發現 {0}")
        );

        Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo("有新版本可更新"));
    }

    [Test]
    public void Render_ShowWhenAvailableAndReady_ShowsReadyText() {
        GivenReady("1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = RenderAvailableIndicator();

        Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo("v1.2.3 可套用"));
    }

    [TestCase(UpdatePhase.NotInstalled)]
    [TestCase(UpdatePhase.ManagedByStore)]
    [TestCase(UpdatePhase.Idle)]
    [TestCase(UpdatePhase.Checking)]
    [TestCase(UpdatePhase.UpToDate)]
    [TestCase(UpdatePhase.Downloading)]
    [TestCase(UpdatePhase.Applying)]
    [TestCase(UpdatePhase.Failed)]
    public void Render_ShowWhenAvailableAndOtherPhase_HasNoOutput(UpdatePhase phase) {
        GivenPhase(phase, "1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = RenderAvailableIndicator();

        Assert.That(cut.FindAll("button"), Is.Empty);
    }

    private void GivenPhase(UpdatePhase phase, string? version) {
        service.State.Returns(new UpdateState {
            Phase = phase,
            CurrentVersion = "1.0.0",
            AvailableVersion = version
        });
    }

    private IRenderedComponent<UpdateReadyIndicator> RenderAvailableIndicator(
        Action<ComponentParameterCollectionBuilder<UpdateReadyIndicator>>? configure = null
    ) {
        return Context.Render<UpdateReadyIndicator>(parameters => {
            parameters
                .Add(p => p.Href, "/settings")
                .Add(p => p.ShowWhenAvailable, true);
            configure?.Invoke(parameters);
        });
    }
}
