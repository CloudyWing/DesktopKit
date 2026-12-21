using Bunit;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Theme;

[TestFixture]
public sealed class AppearanceSettingsSectionTests : ComponentTestFixture {
    [SetUp]
    public void SetUpService() {
        IThemePreferenceStore store = Substitute.For<IThemePreferenceStore>();
        store.Load().Returns(ThemeMode.System);
        store.SaveAsync(Arg.Any<ThemeMode>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        Context.Services.AddSingleton(new ThemeService(store));
    }

    [Test]
    public void Render_Default_ShowsTitleDescriptionAndSelector() {
        IRenderedComponent<AppearanceSettingsSection> cut = Context.Render<AppearanceSettingsSection>();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("外觀"));
            Assert.That(cut.GetVisibleText(), Does.Contain("選擇淺色、深色，或跟隨 Windows 的設定。"));
            Assert.That(cut.FindToggleItem("淺色"), Is.Not.Null);
            Assert.That(cut.Find(".content-card"), Is.Not.Null);
        }
    }

    [Test]
    public void Render_CustomTexts_OverridesTitleDescriptionAndLabel() {
        IRenderedComponent<AppearanceSettingsSection> cut = Context.Render<AppearanceSettingsSection>(parameters => parameters
            .Add(p => p.Title, "畫面外觀")
            .Add(p => p.Description, "自訂說明")
            .Add(p => p.Label, "配色")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("畫面外觀"));
            Assert.That(cut.GetVisibleText(), Does.Contain("自訂說明"));
            Assert.That(cut.GetVisibleText(), Does.Contain("配色"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("選擇淺色、深色"));
        }
    }
}
