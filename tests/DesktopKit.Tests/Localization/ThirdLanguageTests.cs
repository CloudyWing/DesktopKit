using Bunit;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Localization.ThirdLanguage;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Updates.MudBlazor;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Localization;

[TestFixture]
[SetUICulture("ja-JP")]
public sealed class ThirdLanguageTests : ComponentTestFixture {
    [SetUp]
    public void RegisterAppResources() {
        DesktopKitLocalization.ResetResourceSourcesForTesting();
        DesktopKitLocalization.AddResourceSource(typeof(ThirdLanguageTextResources));
    }

    [TearDown]
    public void ResetAppResources() {
        DesktopKitLocalization.ResetResourceSourcesForTesting();
    }

    [Test]
    public async Task PromptService_ConfirmAsyncWithoutTexts_UsesAppJapaneseButtonsAsync() {
        IPromptPresenter presenter = Substitute.For<IPromptPresenter>();
        presenter.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(Task.FromResult(true));
        PromptService sut = new();
        sut.Attach(presenter);

        await sut.ConfirmAsync("Title", "Message");

        await presenter.Received(1).ConfirmAsync("Title", "Message", "決定", "キャンセル");
    }

    [Test]
    public void DiagnosticInfo_CreateDefault_UsesAppJapaneseLabelsAndFallsBackToEnglishForMissingKey() {
        IReadOnlyList<DiagnosticItem> items = DiagnosticInfo.CreateDefault("1.2.3", @"C:\Data\logs");

        Assert.That(
            items.Select(item => item.Label),
            Is.EqualTo(new[] { "バージョン", "OS", ".NET バージョン", "Log folder" })
        );
    }

    [Test]
    public void UpdateMessages_CheckFailed_UsesAppJapanese() {
        Assert.That(UpdateMessages.CheckFailed, Is.EqualTo("更新を確認できませんでした。"));
    }

    [Test]
    public void UpdateMessages_KeyNotInAppResource_FallsBackToEnglish() {
        Assert.That(UpdateMessages.DownloadFailed, Is.EqualTo("Try again later."));
    }

    [Test]
    public void AboutSection_Default_UsesAppJapaneseAndFallsBackToEnglish() {
        Context.Services.AddSingleton(Substitute.For<ISnackbar>());
        Context.Services.AddSingleton(Substitute.For<IClipboardService>());
        Context.Services.AddSingleton(Substitute.For<IExternalLauncher>());

        IRenderedComponent<AboutSection> cut = Context.Render<AboutSection>(parameters => parameters
            .Add(section => section.AppName, "Workbench")
            .Add(section => section.Version, "2.4.0")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("現在のバージョン"));
            Assert.That(cut.HasButton("診断情報をコピー"), Is.True);
            Assert.That(cut.HasButton("Open log folder"), Is.True);
        }
    }

    [Test]
    public void UpdateSettingsPanel_Idle_UsesAppJapaneseAndFallsBackToEnglish() {
        IUpdateService service = Substitute.For<IUpdateService>();
        service.State.Returns(new UpdateState { Phase = UpdatePhase.Idle, CurrentVersion = "1.0.0" });
        service.IsAutoCheckEnabled.Returns(true);
        service.DownloadMode.Returns(UpdateDownloadMode.Automatic);
        service.GetApplyAvailability().Returns(new UpdateApplyAvailability { CanApply = true });
        Context.Services.AddSingleton(service);
        Context.Services.AddSingleton(Substitute.For<ISnackbar>());

        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("まだ更新を確認していません"));
            Assert.That(cut.HasButton("更新を確認"), Is.True);
            Assert.That(cut.GetVisibleText(), Does.Contain("Software updates"));
        }
    }
}
