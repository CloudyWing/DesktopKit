using Bunit;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Updates.MudBlazor;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Localization;

[TestFixture]
[SetUICulture("en-US")]
public sealed class UpdateComponentEnglishTextTests : ComponentTestFixture {
    private IUpdateService service = null!;

    [SetUp]
    public void SetUpService() {
        service = Substitute.For<IUpdateService>();
        GivenState(UpdatePhase.Idle);
        service.IsAutoCheckEnabled.Returns(true);
        service.DownloadMode.Returns(UpdateDownloadMode.Automatic);
        service.GetApplyAvailability().Returns(new UpdateApplyAvailability { CanApply = true });
        Context.Services.AddSingleton(service);
        Context.Services.AddSingleton(Substitute.For<ISnackbar>());
    }

    [Test]
    public void UpdateSettingsPanel_Idle_ShowsEnglishTexts() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("Software updates"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Haven't checked for updates yet"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Check for updates automatically"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Download in the background automatically"));
            Assert.That(cut.HasButton("Check for updates"), Is.True);
            Assert.That(EnglishTextTests.ContainsCjk(cut.GetVisibleText()), Is.False);
        }
    }

    [TestCase(UpdatePhase.NotInstalled, null, null, "This isn't an installed version, so automatic updates aren't available")]
    [TestCase(UpdatePhase.Checking, null, null, "Checking for updates")]
    [TestCase(UpdatePhase.UpToDate, null, null, "You're up to date (v1.0.0).")]
    [TestCase(UpdatePhase.Available, "2.0.0", null, "New version available: v2.0.0")]
    [TestCase(UpdatePhase.Ready, "2.0.0", null, "v2.0.0 has downloaded and is ready to apply")]
    [TestCase(UpdatePhase.Applying, "2.0.0", null, "Applying the update")]
    public void UpdateSettingsPanel_Phase_ShowsEnglishStatus(
        UpdatePhase phase,
        string? availableVersion,
        string? failureReason,
        string expectedText
    ) {
        GivenState(phase, availableVersion, failureReason);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.GetVisibleText(), Does.Contain(expectedText));
    }

    [TestCase(UpdateFailureKind.Check, null, "Server unreachable.", "Couldn't check for updates: Server unreachable.")]
    [TestCase(UpdateFailureKind.Download, "2.0.0", "Disk is full.", "Couldn't download the update: Disk is full.")]
    [TestCase(UpdateFailureKind.Download, null, "Disk is full.", "Couldn't download the update: Disk is full.")]
    [TestCase(UpdateFailureKind.Check, null, null, "Couldn't check for updates")]
    [TestCase(UpdateFailureKind.None, null, "Unknown.", "The update failed: Unknown.")]
    public void UpdateSettingsPanel_Failed_ShowsEnglishStatusOfFailureKind(
        UpdateFailureKind failureKind,
        string? availableVersion,
        string? failureReason,
        string expectedText
    ) {
        GivenState(UpdatePhase.Failed, availableVersion, failureReason, failureKind);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.GetVisibleText(), Does.Contain(expectedText));
    }

    [Test]
    public void UpdateSettingsPanel_ReadyState_ShowsEnglishApplyButton() {
        GivenState(UpdatePhase.Ready, "2.0.0");

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.HasButton("Apply and restart"), Is.True);
            Assert.That(cut.GetVisibleText(), Does.Contain("The update finishes after the app restarts."));
        }
    }

    [Test]
    public void UpdateSettingsPanel_ApplyBlocked_ShowsEnglishPrefixAndReason() {
        GivenState(UpdatePhase.Ready, "2.0.0");
        service.ApplyAndRestartAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new UpdateApplyResult { Status = UpdateApplyStatus.HookFailed, Reason = "Unsaved changes remain." }));
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("Apply and restart").Click();

        Assert.That(cut.GetVisibleText(), Does.Contain("Apply cancelled: Unsaved changes remain."));
    }

    [Test]
    public void UpdateSettingsPanel_ParameterIsEmptyString_UsesEmptyStringInsteadOfResource() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(panel => panel.Title, "")
            .Add(panel => panel.Description, "Custom description")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("Software updates"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Custom description"));
        }
    }

    [TestCase(true, "Choose how the app checks for and downloads updates, or check now.")]
    [TestCase(false, "Choose whether the app checks for updates automatically, or check now.")]
    public void UpdateSettingsPanel_DefaultDescription_DependsOnModeVisibility(bool showDownloadMode, string expected) {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(panel => panel.ShowDownloadMode, showDownloadMode)
        );

        Assert.That(cut.GetVisibleText(), Does.Contain(expected));
    }

    [Test]
    public void UpdateReadyIndicator_Ready_ShowsEnglishLabelAndAccessibleName() {
        GivenState(UpdatePhase.Ready, "1.2.3");

        IRenderedComponent<UpdateReadyIndicator> cut = Context.Render<UpdateReadyIndicator>(parameters => parameters
            .Add(indicator => indicator.Href, "/about")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo("v1.2.3 ready to apply"));
            Assert.That(cut.HasButton("v1.2.3 ready to apply, go to settings"), Is.True);
        }
    }

    [TestCase("1.2.3", "v1.2.3 available")]
    [TestCase(null, "Update available")]
    public void UpdateReadyIndicator_Available_ShowsEnglishLabel(string? version, string expected) {
        GivenState(UpdatePhase.Available, version);

        IRenderedComponent<UpdateReadyIndicator> cut = Context.Render<UpdateReadyIndicator>(parameters => parameters
            .Add(indicator => indicator.Href, "/about")
            .Add(indicator => indicator.ShowWhenAvailable, true)
        );

        Assert.That(cut.Find(".dk-update-indicator-label").TextContent, Is.EqualTo(expected));
    }

    private void GivenState(
        UpdatePhase phase,
        string? availableVersion = null,
        string? failureReason = null,
        UpdateFailureKind failureKind = UpdateFailureKind.None
    ) {
        service.State.Returns(new UpdateState {
            Phase = phase,
            CurrentVersion = "1.0.0",
            AvailableVersion = availableVersion,
            DownloadPercent = 0,
            FailureReason = failureReason,
            FailureKind = failureKind
        });
    }
}
