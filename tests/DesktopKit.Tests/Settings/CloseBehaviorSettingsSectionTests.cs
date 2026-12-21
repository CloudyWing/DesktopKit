using Bunit;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.AspNetCore.Components;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Settings;

[TestFixture]
public sealed class CloseBehaviorSettingsSectionTests : ComponentTestFixture {
    private static readonly SettingOption<TestBehavior>[] Options = [
        new() { Value = TestBehavior.Exit, Text = "結束程式" },
        new() { Value = TestBehavior.MinimizeToTray, Text = "縮到系統匣，程式繼續執行" }
    ];

    [Test]
    public void Render_Options_RendersRadioPerOptionWithValueChecked() {
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = RenderSection(TestBehavior.MinimizeToTray);

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll("input[type=radio]"), Has.Count.EqualTo(2));
            Assert.That(cut.FindRadio("結束程式").IsChecked(), Is.False);
            Assert.That(cut.FindRadio("縮到系統匣，程式繼續執行").IsChecked(), Is.True);
            Assert.That(cut.Find("h6").TextContent, Is.EqualTo("關閉視窗時"));
            Assert.That(cut.GetVisibleText(), Does.Contain("設定按下視窗右上角關閉按鈕後的程式行為。"));
            Assert.That(cut.Find("fieldset legend").TextContent, Is.EqualTo("關閉行為"));
        }
    }

    [Test]
    public void ClickRadio_RaisesValueChangedWithOptionValue() {
        TestBehavior? received = null;
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = RenderSection(
            TestBehavior.Exit,
            parameters => parameters.Add(p => p.ValueChanged, EventCallback.Factory.Create<TestBehavior>(this, value => received = value))
        );

        cut.FindRadio("縮到系統匣，程式繼續執行").GetInput().Click();

        Assert.That(received, Is.EqualTo(TestBehavior.MinimizeToTray));
    }

    [Test]
    public void Render_CustomTexts_OverridesTitleDescriptionAndLegend() {
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = RenderSection(
            TestBehavior.Exit,
            parameters => parameters
                .Add(p => p.Title, "When closing")
                .Add(p => p.Description, "Choose what happens.")
                .Add(p => p.Legend, "Behavior")
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find("h6").TextContent, Is.EqualTo("When closing"));
            Assert.That(cut.GetVisibleText(), Does.Contain("Choose what happens."));
            Assert.That(cut.Find("fieldset legend").TextContent, Is.EqualTo("Behavior"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("關閉視窗時"));
        }
    }

    [Test]
    public void Render_Saving_ShowsSavingIndicatorAndDisablesRadios() {
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = RenderSection(
            TestBehavior.Exit,
            parameters => parameters.Add(p => p.Saving, true)
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("正在保存設定…"));
            Assert.That(cut.FindAll("input[type=radio]").Select(input => input.IsDisabled()), Is.All.True);
        }
    }

    [Test]
    public void Render_NotSaving_NoSavingIndicatorAndRadiosEnabled() {
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = RenderSection(TestBehavior.Exit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("正在保存設定…"));
            Assert.That(cut.FindAll("input[type=radio]").Select(input => input.IsDisabled()), Is.All.False);
        }
    }

    [Test]
    public void Render_Disabled_DisablesRadios() {
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = RenderSection(
            TestBehavior.Exit,
            parameters => parameters.Add(p => p.Disabled, true)
        );

        Assert.That(cut.FindAll("input[type=radio]").Select(input => input.IsDisabled()), Is.All.True);
    }

    [Test]
    public void Render_ErrorText_ShowsErrorAlert() {
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = RenderSection(
            TestBehavior.Exit,
            parameters => parameters.Add(p => p.ErrorText, "無法保存設定，請稍後再試。")
        );

        Assert.That(cut.Find("[class*=mud-alert-outlined-error]").TextContent, Does.Contain("無法保存設定，請稍後再試。"));
    }

    [Test]
    public void Render_NoErrorText_NoAlert() {
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = RenderSection(TestBehavior.Exit);

        Assert.That(cut.FindAll("[class*=mud-alert]"), Is.Empty);
    }

    [Test]
    public void Render_EmptyOptions_ShowsTitleOnly() {
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = Context.Render<CloseBehaviorSettingsSection<TestBehavior>>(parameters => parameters
            .Add(p => p.Options, [])
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.Find("h6").TextContent, Is.EqualTo("關閉視窗時"));
            Assert.That(cut.FindAll("input[type=radio]"), Is.Empty);
        }
    }

    [Test]
    public void Render_NullOptions_Throws() {
        Assert.That(
            () => Context.Render<CloseBehaviorSettingsSection<TestBehavior>>(parameters => parameters.Add(p => p.Options, null!)),
            Throws.InstanceOf<ArgumentNullException>()
        );
    }

    [Test]
    public void Render_Always_NoSaveButton() {
        IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> cut = RenderSection(TestBehavior.Exit);

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.HasButton("儲存"), Is.False);
            Assert.That(cut.FindAll("button"), Is.Empty);
        }
    }

    private IRenderedComponent<CloseBehaviorSettingsSection<TestBehavior>> RenderSection(
        TestBehavior value,
        Action<ComponentParameterCollectionBuilder<CloseBehaviorSettingsSection<TestBehavior>>>? configure = null
    ) {
        return Context.Render<CloseBehaviorSettingsSection<TestBehavior>>(parameters => {
            parameters
                .Add(p => p.Options, Options)
                .Add(p => p.Value, value);
            configure?.Invoke(parameters);
        });
    }

    private enum TestBehavior {
        Exit,
        MinimizeToTray
    }
}
