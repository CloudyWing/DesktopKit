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
public sealed class UpdateSettingsPanelManagedByStoreTests : ComponentTestFixture {
    [SetUp]
    public void SetUpService() {
        IUpdateService service = Substitute.For<IUpdateService>();
        service.State.Returns(new UpdateState { Phase = UpdatePhase.ManagedByStore, CurrentVersion = "1.0.0" });
        service.IsAutoCheckEnabled.Returns(true);
        service.DownloadMode.Returns(UpdateDownloadMode.Automatic);
        service.GetApplyAvailability().Returns(new UpdateApplyAvailability { CanApply = false });
        Context.Services.AddSingleton(service);
        Context.Services.AddSingleton(Substitute.For<ISnackbar>());
    }

    [Test]
    public void Render_ManagedByStore_ShowsStoreStatusText() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        Assert.That(cut.GetVisibleText(), Does.Contain("由 Microsoft Store 更新"));
    }

    [Test]
    public void Render_ManagedByStore_HidesSwitchModeSelectionAndCheckButton() {
        IRenderedComponent<UpdateSettingsPanel> cut = Context.Render<UpdateSettingsPanel>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll(".mud-switch"), Is.Empty);
            Assert.That(cut.FindAll("fieldset"), Is.Empty);
            Assert.That(cut.HasButton("檢查更新"), Is.False);
            Assert.That(cut.HasButton("套用並重新啟動"), Is.False);
        }
    }
}
