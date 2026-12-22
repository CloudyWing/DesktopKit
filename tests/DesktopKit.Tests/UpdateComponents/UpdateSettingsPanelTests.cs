using Bunit;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Updates.MudBlazor;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.UpdateComponents;

[TestFixture]
public sealed class UpdateSettingsPanelTests : ComponentTestFixture {
    private IUpdateService service = null!;
    private ISnackbar snackbar = null!;

    [SetUp]
    public void SetUpService() {
        service = Substitute.For<IUpdateService>();
        GivenState(UpdatePhase.Idle);
        service.IsAutoCheckEnabled.Returns(true);
        service.DownloadMode.Returns(UpdateDownloadMode.Automatic);
        service.GetApplyAvailability().Returns(new UpdateApplyAvailability { CanApply = true });
        service.CheckAsync(Arg.Any<CancellationToken>()).Returns(callInfo => Task.FromResult(service.State));
        service.DownloadAsync(Arg.Any<CancellationToken>()).Returns(callInfo => Task.FromResult(service.State));
        service.ApplyAndRestartAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new UpdateApplyResult { Status = UpdateApplyStatus.Started }));
        service.SetAutoCheckEnabledAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        service.SetDownloadModeAsync(Arg.Any<UpdateDownloadMode>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        Context.Services.AddSingleton(service);

        snackbar = Substitute.For<ISnackbar>();
        Context.Services.AddSingleton(snackbar);
    }

    [TestCase(UpdatePhase.NotInstalled, null, 0, null, "目前不是安裝版，無法自動更新", false)]
    [TestCase(UpdatePhase.Idle, null, 0, null, "尚未檢查更新", true)]
    [TestCase(UpdatePhase.Checking, null, 0, null, "正在檢查更新", false)]
    [TestCase(UpdatePhase.UpToDate, null, 0, null, "目前已是最新版本（v1.0.0）。", true)]
    public void Render_Phase_ShowsTextAndButtonAvailability(
        UpdatePhase phase,
        string? version,
        int percent,
        string? failureReason,
        string expectedText,
        bool checkEnabled
    ) {
        GivenState(phase, version, percent, failureReason);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain(expectedText));
            Assert.That(cut.FindButton("檢查更新").IsDisabled(), Is.EqualTo(!checkEnabled));
            Assert.That(cut.HasButton("套用並重新啟動"), Is.False);
        }
    }

    [Test]
    public void Render_Downloading_ShowsProgressBar() {
        GivenState(UpdatePhase.Downloading, "1.2.3", 40);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.FindAll("[role=progressbar]"), Has.Count.EqualTo(1));
    }

    [Test]
    public void Render_Idle_DoesNotShowProgressBar() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.FindAll("[role=progressbar]"), Is.Empty);
    }

    [Test]
    public void Render_Always_ShowsCurrentVersionAndCustomTitle() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.Title, "更新設定")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("目前版本 v1.0.0"));
            Assert.That(cut.GetVisibleText(), Does.Contain("更新設定"));
        }
    }

    [Test]
    public void Render_Always_ShowsCurrentVersionChip() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-card-header-row h6").TextContent, Is.EqualTo("軟體更新"));
            Assert.That(cut.Find(".dk-card-header-row .mud-chip").TextContent.Trim(), Is.EqualTo("目前版本 v1.0.0"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("目前版本："));
        }
    }

    [Test]
    public void Render_Always_ShowsDescriptionInContentCard() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll(".content-card"), Has.Count.EqualTo(1));
            Assert.That(cut.GetVisibleText(), Does.Contain("設定自動檢查更新與新版下載方式，或立即手動檢查更新。"));
        }
    }

    [TestCase(true, null, "設定自動檢查更新與新版下載方式，或立即手動檢查更新。")]
    [TestCase(false, null, "設定自動檢查更新，或立即手動檢查更新。")]
    [TestCase(true, "自訂說明", "自訂說明")]
    [TestCase(false, "自訂說明", "自訂說明")]
    public void Render_Description_DependsOnModeVisibilityUnlessSpecified(
        bool showDownloadMode,
        string? description,
        string expected
    ) {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.ShowDownloadMode, showDownloadMode)
            .Add(p => p.Description, description)
        );

        Assert.That(cut.GetVisibleText(), Does.Contain(expected));
    }

    [Test]
    public void Render_CustomTexts_OverridesLabels() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.Description, "自訂說明")
            .Add(p => p.AutoCheckLabel, "自訂自動檢查")
            .Add(p => p.ModeLegend, "自訂模式")
            .Add(p => p.AutomaticModeText, "自訂自動")
            .Add(p => p.ManualModeText, "自訂手動")
            .Add(p => p.CheckButtonText, "自訂檢查")
            .Add(p => p.CurrentVersionFormat, "版本 {0}")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("自訂說明"));
            Assert.That(cut.FindCheckbox("自訂自動檢查"), Is.Not.Null);
            Assert.That(cut.Find("fieldset legend").TextContent, Is.EqualTo("自訂模式"));
            Assert.That(cut.FindRadio("自訂自動"), Is.Not.Null);
            Assert.That(cut.FindRadio("自訂手動"), Is.Not.Null);
            Assert.That(cut.HasButton("自訂檢查"), Is.True);
            Assert.That(cut.Find(".mud-chip").TextContent.Trim(), Is.EqualTo("版本 1.0.0"));
        }
    }

    [Test]
    public void Render_CustomButtonTexts_UsesThemInAvailable() {
        GivenState(UpdatePhase.Available, "1.2.3", releaseNotes: "內容");

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.DownloadButtonText, "立即下載")
            .Add(p => p.DismissButtonText, "略過")
            .Add(p => p.ReleaseNotesTitle, "更新內容")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.HasButton("立即下載"), Is.True);
            Assert.That(cut.HasButton("略過"), Is.True);
            Assert.That(cut.GetVisibleText(), Does.Contain("更新內容"));
        }
    }

    [Test]
    public void Render_CustomButtonTexts_UsesThemInDownloadingAndReady() {
        GivenState(UpdatePhase.Downloading, "1.2.3", 10);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.CancelDownloadButtonText, "中止下載")
            .Add(p => p.ApplyButtonText, "立即套用")
        );
        bool cancelShown = cut.HasButton("中止下載");

        GivenState(UpdatePhase.Ready, "1.2.3", 100);
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.HasButton("立即套用"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(cancelShown, Is.True);
            Assert.That(cut.HasButton("立即套用"), Is.True);
        }
    }

    [Test]
    public void Render_ChildContent_ShowsAppSpecificSettings() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .AddChildContent("<span>自訂來源設定</span>")
        );

        Assert.That(cut.GetVisibleText(), Does.Contain("自訂來源設定"));
    }

    [Test]
    public void Render_ReadyAndGateDenies_ShowsReasonAndDisablesApply() {
        GivenState(UpdatePhase.Ready, "1.2.3", 100);
        service.GetApplyAvailability().Returns(new UpdateApplyAvailability { CanApply = false, Reason = "匯出進行中" });

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("匯出進行中"));
            Assert.That(cut.FindButton("套用並重新啟動").IsDisabled(), Is.True);
        }
    }

    [Test]
    public void Click_CheckButton_CallsCheckOnce() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("檢查更新").Click();

        service.Received(1).CheckAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public void Click_ApplyButtonAndStarted_CallsApplyOnceWithoutCancelMessage() {
        GivenState(UpdatePhase.Ready, "1.2.3", 100);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("套用並重新啟動").Click();

        service.Received(1).ApplyAndRestartAsync(Arg.Any<CancellationToken>());
        Assert.That(cut.GetVisibleText(), Does.Not.Contain("已取消套用"));
    }

    [Test]
    public void Click_ApplyButtonAndBlocked_ShowsCancelReason() {
        GivenState(UpdatePhase.Ready, "1.2.3", 100);
        service.ApplyAndRestartAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new UpdateApplyResult { Status = UpdateApplyStatus.HookFailed, Reason = "尚有未儲存的資料" }));
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("套用並重新啟動").Click();

        Assert.That(cut.GetVisibleText(), Does.Contain("已取消套用：尚有未儲存的資料"));
    }

    [Test]
    public void Render_CustomApplyCancelledPrefix_UsesIt() {
        GivenState(UpdatePhase.Ready, "1.2.3", 100);
        service.ApplyAndRestartAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new UpdateApplyResult { Status = UpdateApplyStatus.HookFailed, Reason = "尚有未儲存的資料" }));
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.ApplyCancelledPrefix, "套用中止")
        );

        cut.FindButton("套用並重新啟動").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("套用中止：尚有未儲存的資料"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("已取消套用"));
        }
    }

    [Test]
    public void Render_AutoCheckEnabled_SwitchIsOnByDefault() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.Find("input[type=checkbox]").HasAttribute("checked"), Is.True);
    }

    [Test]
    public void Change_AutoCheckSwitch_CallsSetAutoCheckEnabled() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.Find("input[type=checkbox]").Change(false);

        service.Received(1).SetAutoCheckEnabledAsync(false, Arg.Any<CancellationToken>());
    }

    [Test]
    public void Render_NotInstalled_AutoCheckSwitchStaysEnabled() {
        GivenState(UpdatePhase.NotInstalled);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.Find("input[type=checkbox]").HasAttribute("disabled"), Is.False);
    }

    [Test]
    public void Render_ShowDownloadModeNotSet_ShowsModeOptions() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.FindAll("fieldset"), Has.Count.EqualTo(1));
    }

    [Test]
    public void Render_ShowDownloadModeFalse_HidesModeOptionsButKeepsAutoCheckSwitch() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.ShowDownloadMode, false)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll("fieldset"), Is.Empty);
            Assert.That(cut.FindAll("input[type=radio]"), Is.Empty);
            Assert.That(cut.FindAll("input[type=checkbox]"), Has.Count.EqualTo(1));
        }

        service.DidNotReceive().SetDownloadModeAsync(Arg.Any<UpdateDownloadMode>(), Arg.Any<CancellationToken>());
    }

    [TestCase(true, null, "目前為手動下載模式", true)]
    [TestCase(false, null, "目前為手動下載模式", false)]
    [TestCase(false, "按下「下載」取得新版本。", "按下「下載」取得新版本。", true)]
    public void Render_AvailableInManualMode_ShowsHintAccordingToModeVisibility(
        bool showDownloadMode,
        string? manualModeHint,
        string expectedText,
        bool expected
    ) {
        GivenState(UpdatePhase.Available, "2.5.0");
        service.DownloadMode.Returns(UpdateDownloadMode.Manual);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.ShowDownloadMode, showDownloadMode)
            .Add(p => p.ManualModeHint, manualModeHint)
        );

        Assert.That(cut.GetVisibleText().Contains(expectedText, StringComparison.Ordinal), Is.EqualTo(expected));
    }

    [TestCase(UpdateDownloadMode.Automatic, true, false)]
    [TestCase(UpdateDownloadMode.Manual, false, true)]
    public void Render_Mode_RadioReflectsServiceMode(UpdateDownloadMode mode, bool automaticChecked, bool manualChecked) {
        service.DownloadMode.Returns(mode);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindRadio("自動背景下載").IsChecked(), Is.EqualTo(automaticChecked));
            Assert.That(cut.FindRadio("由我按下才下載").IsChecked(), Is.EqualTo(manualChecked));
            Assert.That(cut.Find("fieldset legend").TextContent, Is.EqualTo("更新模式"));
        }
    }

    [Test]
    public void ClickManualRadio_CallsSetDownloadModeAsync() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindRadio("由我按下才下載").GetInput().Click();

        service.Received(1).SetDownloadModeAsync(UpdateDownloadMode.Manual, Arg.Any<CancellationToken>());
    }

    [Test]
    public void StateChanged_RaisedFromAnotherThread_RerendersPanel() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();
        GivenState(UpdatePhase.UpToDate);

        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);

        cut.WaitForState(() => cut.GetVisibleText().Contains("目前已是最新版本"));
        Assert.That(cut.GetVisibleText(), Does.Contain("目前已是最新版本"));
    }

    [TestCase(UpdateFailureKind.Check, null, "無法檢查更新：請稍後再試。")]
    [TestCase(UpdateFailureKind.Check, "1.2.3", "無法檢查更新：請稍後再試。")]
    [TestCase(UpdateFailureKind.Download, "1.2.3", "無法下載更新：請稍後再試。")]
    [TestCase(UpdateFailureKind.Download, null, "無法下載更新：請稍後再試。")]
    [TestCase(UpdateFailureKind.None, null, "更新失敗：請稍後再試。")]
    [TestCase(UpdateFailureKind.None, "1.2.3", "更新失敗：請稍後再試。")]
    public void Render_Failed_UsesPrefixOfFailureKindRegardlessOfAvailableVersion(
        UpdateFailureKind failureKind,
        string? availableVersion,
        string expectedText
    ) {
        GivenState(UpdatePhase.Failed, availableVersion, 0, "請稍後再試。", failureKind: failureKind);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-sub-panel").TextContent, Does.Contain(expectedText));
            Assert.That(cut.FindButton("檢查更新").IsDisabled(), Is.False);
        }
    }

    [Test]
    public void Render_ServiceStateChangesDuringRender_UsesOneSnapshotPerRender() {
        UpdateState available = new() { Phase = UpdatePhase.Available, CurrentVersion = "1.0.0", AvailableVersion = "2.5.0" };
        UpdateState failed = new() {
            Phase = UpdatePhase.Failed,
            CurrentVersion = "1.0.0",
            FailureReason = "請稍後再試。",
            FailureKind = UpdateFailureKind.Check
        };
        service.State.Returns(available, failed);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-sub-panel").TextContent, Does.Contain("2.5.0").And.Not.Contain("無法檢查更新"));
            Assert.That(cut.HasButton("下載"), Is.True);
        }
    }

    [Test]
    public void Render_FailedWithoutReason_ShowsOnlyPrefixOfFailureKind() {
        GivenState(UpdatePhase.Failed, null, 0, null, failureKind: UpdateFailureKind.Download);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.Find(".dk-sub-panel").TextContent, Does.Contain("無法下載更新").And.Not.Contain("無法下載更新："));
    }

    [Test]
    public void Render_Always_StatusTextIsPoliteLiveRegion() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        AngleSharp.Dom.IElement status = cut.FindAll("[aria-live=polite]").First(element => element.TextContent.Contains("尚未檢查更新"));
        Assert.That(status.GetAttribute("aria-atomic"), Is.EqualTo("true"));
    }

    [Test]
    public void Render_Downloading_ProgressBarHasAccessibleName() {
        GivenState(UpdatePhase.Downloading, "1.2.3", 40);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.Find("[role=progressbar]").GetAttribute("aria-label"), Is.EqualTo("下載進度（v1.2.3）"));
    }

    [Test]
    public void Click_ApplyButtonAndBlocked_NoticeIsInsideLiveRegion() {
        GivenState(UpdatePhase.Ready, "1.2.3", 100);
        service.ApplyAndRestartAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new UpdateApplyResult { Status = UpdateApplyStatus.Blocked, Reason = "匯出進行中" }));
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("套用並重新啟動").Click();

        AngleSharp.Dom.IElement region = cut.FindAll("[aria-live=polite]").First(element => element.TextContent.Contains("已取消套用：匯出進行中"));
        Assert.That(region, Is.Not.Null);
    }

    [Test]
    public void StateChanged_AfterApplyCancelled_ClearsCancelNotice() {
        GivenState(UpdatePhase.Ready, "1.2.3", 100);
        service.ApplyAndRestartAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new UpdateApplyResult { Status = UpdateApplyStatus.Blocked, Reason = "匯出進行中" }));
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();
        cut.FindButton("套用並重新啟動").Click();
        Assert.That(cut.GetVisibleText(), Does.Contain("已取消套用：匯出進行中"));

        service.ApplyAvailabilityChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);

        cut.WaitForState(() => !cut.GetVisibleText().Contains("已取消套用"));
        Assert.That(cut.GetVisibleText(), Does.Not.Contain("已取消套用"));
    }

    [Test]
    public void StateChanged_ServiceStateChangesAfterEvent_FlagsFollowTheSameSnapshotAsRender() {
        UpdateState ready = new() { Phase = UpdatePhase.Ready, CurrentVersion = "1.0.0", AvailableVersion = "1.2.3" };
        UpdateState idle = new() { Phase = UpdatePhase.Idle, CurrentVersion = "1.0.0" };
        service.State.Returns(ready);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();
        cut.FindButton("套用並重新啟動").Click();
        service.State.Returns(idle, ready);
        int renderCount = cut.RenderCount;

        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);

        cut.WaitForState(() => cut.RenderCount > renderCount);
        Assert.That(cut.HasButton("套用並重新啟動"), Is.False);
    }

    [Test]
    public void Dispose_Panel_UnsubscribesFromServiceEvents() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.Instance.Dispose();

        service.Received().StateChanged -= Arg.Any<EventHandler>();
        service.Received().ApplyAvailabilityChanged -= Arg.Any<EventHandler>();
    }

    [Test]
    public void Render_UpToDate_ShowsDemoTextWithCurrentVersion() {
        GivenState(UpdatePhase.UpToDate);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.Find(".dk-sub-panel").TextContent, Does.Contain("目前已是最新版本（v1.0.0）。"));
    }

    [Test]
    public void Render_Available_ShowsDemoTitleWithVersion() {
        GivenState(UpdatePhase.Available, "2.5.0");

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.Find("[class*=mud-alert-outlined-info]").TextContent, Does.Contain("有新版本可用：v2.5.0"));
    }

    [Test]
    public void Render_Available_ShowsDownloadAndDismissButtons() {
        GivenState(UpdatePhase.Available, "2.5.0");

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindButton("下載").IsDisabled(), Is.False);
            Assert.That(cut.FindButton("取消").IsDisabled(), Is.False);
            Assert.That(cut.FindButton("下載").ClassList, Does.Contain("mud-button-filled"));
            Assert.That(cut.FindButton("取消").ClassList, Does.Contain("mud-button-text"));
        }
    }

    [Test]
    public void Render_AvailableWithNotes_ShowsReleaseNotes() {
        GivenState(UpdatePhase.Available, "2.5.0", releaseNotes: "- 修正問題\n- 新增功能");

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("版本說明"));
            Assert.That(cut.Find(".dk-release-notes").TextContent, Is.EqualTo("- 修正問題\n- 新增功能"));
        }
    }

    [Test]
    public void Render_AvailableWithoutNotes_DoesNotShowReleaseNotesTitle() {
        GivenState(UpdatePhase.Available, "2.5.0", releaseNotes: "  ");

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("版本說明"));
            Assert.That(cut.FindAll(".dk-release-notes"), Is.Empty);
        }
    }

    [Test]
    public void Render_AvailableManualMode_ShowsManualModeHint() {
        service.DownloadMode.Returns(UpdateDownloadMode.Manual);
        GivenState(UpdatePhase.Available, "2.5.0");

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.GetVisibleText(), Does.Contain("目前為手動下載模式，請確認版本說明後按下「下載」。"));
    }

    [Test]
    public void Render_AvailableAutomaticModeWithoutCancel_ShowsNoHint() {
        GivenState(UpdatePhase.Available, "2.5.0");

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("目前為手動下載模式"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("已取消本次下載"));
        }
    }

    [Test]
    public void Render_AvailableAfterCancelDownload_ShowsCancelledHint() {
        GivenState(UpdatePhase.Downloading, "2.5.0", 30);
        service.CancelDownload().Returns(true);
        service.DownloadMode.Returns(UpdateDownloadMode.Manual);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();
        cut.FindButton("取消").Click();
        GivenState(UpdatePhase.Available, "2.5.0");

        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);

        cut.WaitForState(() => cut.GetVisibleText().Contains("已取消本次下載，您可確認版本說明後重新按下「下載」。"));
        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("已取消本次下載，您可確認版本說明後重新按下「下載」。"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("目前為手動下載模式"));
        }
    }

    [Test]
    public void StateChanged_LeavesAvailable_ClearsCancelledHint() {
        GivenState(UpdatePhase.Downloading, "2.5.0", 30);
        service.CancelDownload().Returns(true);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();
        cut.FindButton("取消").Click();
        GivenState(UpdatePhase.Available, "2.5.0");
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.GetVisibleText().Contains("已取消本次下載"));
        GivenState(UpdatePhase.UpToDate);
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.GetVisibleText().Contains("目前已是最新版本"));
        GivenState(UpdatePhase.Available, "2.5.0");

        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);

        cut.WaitForState(() => cut.GetVisibleText().Contains("有新版本可用"));
        Assert.That(cut.GetVisibleText(), Does.Not.Contain("已取消本次下載"));
    }

    [Test]
    public void ClickDownload_CallsDownloadAsync() {
        GivenState(UpdatePhase.Available, "2.5.0");
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("下載").Click();

        service.Received(1).DownloadAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public void ClickDismiss_CallsDismissAvailableUpdateAndShowsDismissedSnackbar() {
        GivenState(UpdatePhase.Available, "2.5.0");
        service.DismissAvailableUpdate().Returns(true);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("取消").Click();

        using (Assert.EnterMultipleScope()) {
            service.Received(1).DismissAvailableUpdate();
            Assert.That(AddedMessages(), Is.EqualTo(new[] { ("已取消本次更新通知。", Severity.Info) }));
        }
    }

    [Test]
    public void ClickDismiss_NotDismissed_ShowsNoSnackbar() {
        GivenState(UpdatePhase.Available, "2.5.0");
        service.DismissAvailableUpdate().Returns(false);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("取消").Click();

        using (Assert.EnterMultipleScope()) {
            service.Received(1).DismissAvailableUpdate();
            Assert.That(AddedMessages(), Is.Empty);
        }
    }

    [Test]
    public void ClickDismiss_CustomDismissedMessage_UsesItInSnackbar() {
        GivenState(UpdatePhase.Available, "2.5.0");
        service.DismissAvailableUpdate().Returns(true);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.DismissedMessage, "已略過")
        );

        cut.FindButton("取消").Click();

        Assert.That(AddedMessages(), Is.EqualTo(new[] { ("已略過", Severity.Info) }));
    }

    [Test]
    public void Render_Downloading_ShowsDemoLabelAndPercent() {
        GivenState(UpdatePhase.Downloading, "2.5.0", 40);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find(".dk-progress-header").TextContent, Does.Contain("下載進度（v2.5.0）"));
            Assert.That(cut.Find(".dk-progress-percent").TextContent, Is.EqualTo("40%"));
            Assert.That(cut.Find("[role=progressbar]").GetAttribute("aria-valuenow"), Is.EqualTo("40"));
        }
    }

    [Test]
    public void Render_Downloading_ShowsErrorTextCancelButton() {
        GivenState(UpdatePhase.Downloading, "2.5.0", 40);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.FindButton("取消").ClassList, Does.Contain("mud-button-text-error"));
    }

    [Test]
    public void Render_Downloading_DoesNotShowDownloadButton() {
        GivenState(UpdatePhase.Downloading, "2.5.0", 40);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.HasButton("下載"), Is.False);
    }

    [Test]
    public void ClickCancelWhileDownloading_CallsCancelDownloadAndShowsCancelledSnackbar() {
        GivenState(UpdatePhase.Downloading, "2.5.0", 40);
        service.CancelDownload().Returns(true);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("取消").Click();

        using (Assert.EnterMultipleScope()) {
            service.Received(1).CancelDownload();
            Assert.That(AddedMessages(), Is.EqualTo(new[] { ("已取消下載更新檔。", Severity.Info) }));
        }
    }

    [Test]
    public void ClickCancelWhileDownloading_CancelReturnsFalse_NoSnackbar() {
        GivenState(UpdatePhase.Downloading, "2.5.0", 40);
        service.CancelDownload().Returns(false);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("取消").Click();

        Assert.That(AddedMessages(), Is.Empty);
    }

    [Test]
    public void Render_Ready_ShowsDemoTitleAndDescription() {
        GivenState(UpdatePhase.Ready, "2.5.0", 100);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        string alertText = cut.Find("[class*=mud-alert-outlined-success]").TextContent;
        using (Assert.EnterMultipleScope()) {
            Assert.That(alertText, Does.Contain("v2.5.0 已下載完成，可立即套用"));
            Assert.That(alertText, Does.Contain("重新啟動應用程式後將自動完成更新。"));
        }
    }

    [Test]
    public void Render_Ready_ShowsOnlyApplyButton() {
        GivenState(UpdatePhase.Ready, "2.5.0", 100);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll(".dk-sub-panel button"), Has.Count.EqualTo(1));
            Assert.That(cut.FindButton("套用並重新啟動").IsDisabled(), Is.False);
        }
    }

    [Test]
    public void Render_Idle_DoesNotShowApplyButton() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.HasButton("套用並重新啟動"), Is.False);
    }

    [Test]
    public void Render_Available_DoesNotShowCheckButton() {
        Assert.That(RenderPhaseHasCheckButton(UpdatePhase.Available), Is.False);
    }

    [Test]
    public void Render_Downloading_DoesNotShowCheckButton() {
        Assert.That(RenderPhaseHasCheckButton(UpdatePhase.Downloading), Is.False);
    }

    [Test]
    public void Render_Ready_DoesNotShowCheckButton() {
        Assert.That(RenderPhaseHasCheckButton(UpdatePhase.Ready), Is.False);
    }

    [Test]
    public void Render_Applying_DoesNotShowCheckButton() {
        Assert.That(RenderPhaseHasCheckButton(UpdatePhase.Applying), Is.False);
    }

    [Test]
    public void Render_CustomStatusFormats_UsesThem() {
        GivenState(UpdatePhase.Available, "2.5.0");
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.UpToDateTextFormat, "最新（{0}）")
            .Add(p => p.AvailableTitleFormat, "發現 {0}")
            .Add(p => p.DownloadProgressFormat, "進度 {0}")
            .Add(p => p.ReadyTitleFormat, "{0} 可套用")
            .Add(p => p.ReadyDescription, "稍後重新啟動")
        );
        string available = cut.Find(".dk-sub-panel").TextContent;

        GivenState(UpdatePhase.UpToDate);
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.GetVisibleText().Contains("最新（1.0.0）"));

        GivenState(UpdatePhase.Downloading, "2.5.0", 10);
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.GetVisibleText().Contains("進度 2.5.0"));
        string progressLabel = cut.Find("[role=progressbar]").GetAttribute("aria-label")!;

        GivenState(UpdatePhase.Ready, "2.5.0", 100);
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.GetVisibleText().Contains("2.5.0 可套用"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(available, Does.Contain("發現 2.5.0"));
            Assert.That(progressLabel, Is.EqualTo("進度 2.5.0"));
            Assert.That(cut.GetVisibleText(), Does.Contain("稍後重新啟動"));
        }
    }

    [Test]
    public void Render_StatusTextSelectorReturnsText_ReplacesFailedText() {
        GivenState(UpdatePhase.Failed, null, 0, "請稍後再試。");

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.StatusTextSelector, state => state.Phase == UpdatePhase.Failed ? "自訂失敗文字" : null)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("自訂失敗文字"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("無法檢查更新"));
        }
    }

    [Test]
    public void Render_StatusTextSelectorReturnsNull_UsesDefault() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.StatusTextSelector, _ => null)
        );

        Assert.That(cut.GetVisibleText(), Does.Contain("尚未檢查更新"));
    }

    [Test]
    public void Render_StatusTextSelector_IsNotUsedForUpToDate() {
        GivenState(UpdatePhase.UpToDate);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.StatusTextSelector, _ => "不應出現")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("目前已是最新版本（v1.0.0）。"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("不應出現"));
        }
    }

    [Test]
    public void Render_VersionBlank_UsesFallbackTexts() {
        service.State.Returns(new UpdateState { Phase = UpdatePhase.UpToDate, CurrentVersion = "" });
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();
        string upToDate = cut.Find(".dk-sub-panel").TextContent;

        service.State.Returns(new UpdateState { Phase = UpdatePhase.Available, CurrentVersion = "1.0.0" });
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.Find(".dk-sub-panel").TextContent.Contains("有新版本可用"));
        string available = cut.Find(".dk-sub-panel").TextContent;

        service.State.Returns(new UpdateState {
            Phase = UpdatePhase.Downloading,
            CurrentVersion = "1.0.0",
            DownloadPercent = 20
        });
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.FindAll("[role=progressbar]").Count == 1);
        string progressLabel = cut.Find("[role=progressbar]").GetAttribute("aria-label")!;

        service.State.Returns(new UpdateState {
            Phase = UpdatePhase.Ready,
            CurrentVersion = "1.0.0",
            DownloadPercent = 100
        });
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.Find(".dk-sub-panel").TextContent.Contains("新版本已下載完成，可立即套用"));
        string ready = cut.Find(".dk-sub-panel").TextContent;

        using (Assert.EnterMultipleScope()) {
            Assert.That(upToDate, Does.Contain("目前已是最新版本。"));
            Assert.That(available, Does.Contain("有新版本可用").And.Not.Contain("v"));
            Assert.That(progressLabel, Is.EqualTo("下載進度"));
            Assert.That(ready, Does.Contain("新版本已下載完成，可立即套用"));
        }
    }

    [Test]
    public void ClickApply_Started_ButtonDisabledWithRestartingText() {
        GivenState(UpdatePhase.Ready, "2.5.0", 100);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("套用並重新啟動").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindButton("正在重新啟動…").IsDisabled(), Is.True);
            Assert.That(cut.HasButton("套用並重新啟動"), Is.False);
        }
    }

    [Test]
    public void ClickApply_Started_NoSnackbar() {
        GivenState(UpdatePhase.Ready, "2.5.0", 100);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("套用並重新啟動").Click();

        Assert.That(AddedMessages(), Is.Empty);
    }

    [Test]
    public void ClickApply_Blocked_ButtonReenabledWithApplyText() {
        GivenState(UpdatePhase.Ready, "2.5.0", 100);
        service.ApplyAndRestartAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new UpdateApplyResult { Status = UpdateApplyStatus.Blocked, Reason = "匯出進行中" }));
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        cut.FindButton("套用並重新啟動").Click();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindButton("套用並重新啟動").IsDisabled(), Is.False);
            Assert.That(cut.HasButton("正在重新啟動…"), Is.False);
        }
    }

    [Test]
    public void StateChanged_LeavesReadyAfterApplyStarted_ReenablesApplyWhenReadyAgain() {
        GivenState(UpdatePhase.Ready, "2.5.0", 100);
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();
        cut.FindButton("套用並重新啟動").Click();
        GivenState(UpdatePhase.UpToDate);
        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);
        cut.WaitForState(() => cut.GetVisibleText().Contains("目前已是最新版本"));
        GivenState(UpdatePhase.Ready, "2.5.0", 100);

        service.StateChanged += Raise.Event<EventHandler>(service, EventArgs.Empty);

        cut.WaitForState(() => cut.HasButton("套用並重新啟動"));
        Assert.That(cut.FindButton("套用並重新啟動").IsDisabled(), Is.False);
    }

    [Test]
    public void Render_Applying_ShowsDisabledRestartingButton() {
        GivenState(UpdatePhase.Applying, "2.5.0", 100);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.FindButton("正在重新啟動…").IsDisabled(), Is.True);
    }

    [Test]
    public void Render_CustomRestartingText_UsesIt() {
        GivenState(UpdatePhase.Applying, "2.5.0", 100);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>(parameters => parameters
            .Add(p => p.RestartingText, "重新啟動中")
        );

        Assert.That(cut.FindButton("重新啟動中").IsDisabled(), Is.True);
    }

    private bool RenderPhaseHasCheckButton(UpdatePhase phase) {
        GivenState(phase, "2.5.0", 50);

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        return cut.HasButton("檢查更新");
    }

    private void GivenState(
        UpdatePhase phase,
        string? version = null,
        int percent = 0,
        string? failureReason = null,
        string? releaseNotes = null,
        UpdateFailureKind failureKind = UpdateFailureKind.None
    ) {
        service.State.Returns(new UpdateState {
            Phase = phase,
            CurrentVersion = "1.0.0",
            AvailableVersion = version,
            DownloadPercent = percent,
            FailureReason = failureReason,
            ReleaseNotes = releaseNotes,
            FailureKind = failureKind
        });
    }

    private List<(string Message, Severity Severity)> AddedMessages() {
        return [.. snackbar.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ISnackbar.Add) && call.GetArguments()[0] is string)
            .Select(call => ((string)call.GetArguments()[0]!, (Severity)call.GetArguments()[1]!))
        ];
    }
}
