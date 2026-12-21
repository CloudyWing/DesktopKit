using System.Globalization;
using Bunit;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.AspNetCore.Components;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Settings;

[TestFixture]
public sealed class StartupSettingsSectionTests : ComponentTestFixture {
    [Test]
    public void ToggleSwitch_RaisesEnabledChanged() {
        bool? received = null;
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.EnabledChanged, EventCallback.Factory.Create<bool>(this, value => received = value))
        );

        cut.FindCheckbox("登入 Windows 時自動啟動").GetInput().Change(true);

        Assert.That(received, Is.True);
    }

    [Test]
    public void ToggleStartMinimized_RaisesStartMinimizedChanged() {
        bool? received = null;
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.Enabled, true)
            .Add(p => p.StartMinimizedChanged, EventCallback.Factory.Create<bool>(this, value => received = value))
        );

        cut.FindCheckbox("啟動時最小化").GetInput().Change(true);

        Assert.That(received, Is.True);
    }

    [Test]
    public void Render_EnabledTrue_SwitchOnAndStartMinimizedEnabledWithoutHint() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.Enabled, true)
            .Add(p => p.StartMinimized, true)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindCheckbox("登入 Windows 時自動啟動").IsChecked(), Is.True);
            Assert.That(cut.FindCheckbox("啟動時最小化").IsChecked(), Is.True);
            Assert.That(cut.FindCheckbox("啟動時最小化").GetInput().IsDisabled(), Is.False);
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("啟用「登入 Windows 時自動啟動」後即可設定此選項。"));
        }
    }

    [Test]
    public void Render_EnabledFalse_StartMinimizedDisabledWithHint() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindCheckbox("登入 Windows 時自動啟動").IsChecked(), Is.False);
            Assert.That(cut.FindCheckbox("登入 Windows 時自動啟動").GetInput().IsDisabled(), Is.False);
            Assert.That(cut.FindCheckbox("啟動時最小化").GetInput().IsDisabled(), Is.True);
            Assert.That(cut.GetVisibleText(), Does.Contain("啟用「登入 Windows 時自動啟動」後即可設定此選項。"));
        }
    }

    [Test]
    public void Render_ShowStartMinimizedFalse_HidesCheckbox() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters.Add(p => p.ShowStartMinimized, false));

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll("input[type=checkbox]"), Has.Count.EqualTo(1));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("啟動時最小化"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("即可設定此選項"));
        }
    }

    [Test]
    public void Render_Disabled_DisablesInputsAndShowsReason() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.Enabled, true)
            .Add(p => p.Disabled, true)
            .Add(p => p.DisabledReason, "無法讀取目前的開機啟動設定。")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll("input[type=checkbox]").Select(input => input.IsDisabled()), Is.All.True);
            Assert.That(cut.GetVisibleText(), Does.Contain("無法讀取目前的開機啟動設定。"));
        }
    }

    [Test]
    public void Render_NotDisabledWithReason_DoesNotShowReason() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.DisabledReason, "無法讀取目前的開機啟動設定。")
        );

        Assert.That(cut.GetVisibleText(), Does.Not.Contain("無法讀取目前的開機啟動設定。"));
    }

    [TestCase(StartupDisabledBy.User, "已被使用者停用，請到 Windows 設定的「啟動應用程式」重新開啟。")]
    [TestCase(StartupDisabledBy.Policy, "已由系統管理原則控制，無法在此變更。")]
    public void Render_DisabledByWithoutReason_ShowsLocalizedTextAndDisablesInputs(StartupDisabledBy disabledBy, string expected) {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.Enabled, true)
            .Add(p => p.DisabledBy, disabledBy)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain(expected));
            Assert.That(cut.FindAll("input[type=checkbox]").Select(input => input.IsDisabled()), Is.All.True);
        }
    }

    [TestCase(StartupDisabledBy.User)]
    [TestCase(StartupDisabledBy.Policy)]
    public void Render_DisabledByAndEnabledFalse_DoesNotShowStartMinimizedHint(StartupDisabledBy disabledBy) {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.Enabled, false)
            .Add(p => p.DisabledBy, disabledBy)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindCheckbox("啟動時最小化").GetInput().IsDisabled(), Is.True);
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("啟用「登入 Windows 時自動啟動」後即可設定此選項。"));
        }
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Render_DisabledByWithBlankReason_UsesLocalizedText(string? reason) {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.DisabledBy, StartupDisabledBy.User)
            .Add(p => p.DisabledReason, reason)
        );

        Assert.That(cut.GetVisibleText(), Does.Contain("已被使用者停用，請到 Windows 設定的「啟動應用程式」重新開啟。"));
    }

    [Test]
    public void Render_DisabledByWithReason_ReasonOverridesLocalizedText() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.Disabled, true)
            .Add(p => p.DisabledBy, StartupDisabledBy.Policy)
            .Add(p => p.DisabledReason, "公司原則：請洽 IT。")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("公司原則：請洽 IT。"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("已由系統管理原則控制，無法在此變更。"));
        }
    }

    [Test]
    public void Render_NoDisabledBy_DoesNotShowLocalizedReason() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("已被使用者停用"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("已由系統管理原則控制"));
        }
    }

    [Test]
    public void Render_DisabledByAfterCultureChange_UsesCultureAtRenderTime() {
        CultureInfo original = CultureInfo.CurrentUICulture;

        try {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            IRenderedComponent<StartupSettingsSection> english = RenderSection(parameters => parameters
                .Add(p => p.DisabledBy, StartupDisabledBy.User)
            );

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-TW");
            IRenderedComponent<StartupSettingsSection> chinese = RenderSection(parameters => parameters
                .Add(p => p.DisabledBy, StartupDisabledBy.User)
            );

            using (Assert.EnterMultipleScope()) {
                Assert.That(english.GetVisibleText(), Does.Contain("You turned this off in Windows."));
                Assert.That(chinese.GetVisibleText(), Does.Contain("已被使用者停用"));
            }
        } finally {
            CultureInfo.CurrentUICulture = original;
        }
    }

    [Test]
    public void Render_Saving_ShowsSavingIndicatorAndDisablesInputs() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.Enabled, true)
            .Add(p => p.Saving, true)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("正在保存設定…"));
            Assert.That(cut.FindAll("input[type=checkbox]").Select(input => input.IsDisabled()), Is.All.True);
        }
    }

    [Test]
    public void Render_WarningText_ShowsWarningAlert() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.WarningText, "既有的啟動項目指向其他程式。")
        );

        Assert.That(cut.Find("[class*=mud-alert-outlined-warning]").TextContent, Does.Contain("既有的啟動項目指向其他程式。"));
    }

    [Test]
    public void Render_ErrorText_ShowsErrorAlert() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.ErrorText, "無法加入開機自動啟動。")
        );

        Assert.That(cut.Find("[class*=mud-alert-outlined-error]").TextContent, Does.Contain("無法加入開機自動啟動。"));
    }

    [Test]
    public void Render_NoWarningOrError_NoAlert() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection();

        Assert.That(cut.FindAll("[class*=mud-alert]"), Is.Empty);
    }

    [Test]
    public void Render_CustomTexts_OverridesAllLabels() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection(parameters => parameters
            .Add(p => p.Title, "Startup")
            .Add(p => p.Description, "Start with Windows.")
            .Add(p => p.EnabledLabel, "Run at sign-in")
            .Add(p => p.StartMinimizedLabel, "Start minimized")
            .Add(p => p.StartMinimizedDisabledHint, "Turn on sign-in start first.")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find("h6").TextContent, Is.EqualTo("Startup"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Start with Windows."));
            Assert.That(cut.FindCheckbox("Run at sign-in"), Is.Not.Null);
            Assert.That(cut.FindCheckbox("Start minimized"), Is.Not.Null);
            Assert.That(cut.GetVisibleText(), Does.Contain("Turn on sign-in start first."));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("開機自動啟動"));
        }
    }

    [Test]
    public void Render_Always_NoSaveButton() {
        IRenderedComponent<StartupSettingsSection> cut = RenderSection();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.HasButton("儲存"), Is.False);
            Assert.That(cut.FindAll("button"), Is.Empty);
        }
    }

    private IRenderedComponent<StartupSettingsSection> RenderSection(Action<ComponentParameterCollectionBuilder<StartupSettingsSection>>? configure = null) {
        return Context.Render<StartupSettingsSection>(parameters => configure?.Invoke(parameters));
    }
}
