using AngleSharp.Dom;
using Bunit;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Testing.Components;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Theme;

[TestFixture]
public sealed class ThemeModeSelectorTests : ComponentTestFixture {
    private IThemePreferenceStore store = null!;
    private ThemeService service = null!;

    [SetUp]
    public void SetUpStore() {
        store = Substitute.For<IThemePreferenceStore>();
        store.Load().Returns(ThemeMode.System);
        store.SaveAsync(Arg.Any<ThemeMode>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
    }

    [Test]
    public void Render_Default_NamesTheGroupWithDefaultLabel() {
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector();

        Assert.That(GetGroupName(cut), Is.EqualTo("主題"));
    }

    [Test]
    public void Render_CustomLabel_UsesItAsGroupName() {
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector(label: "外觀");

        Assert.That(GetGroupName(cut), Is.EqualTo("外觀"));
    }

    [TestCase(ThemeMode.System, "跟隨系統")]
    [TestCase(ThemeMode.Light, "淺色")]
    [TestCase(ThemeMode.Dark, "深色")]
    public void Render_InitialMode_MarksOnlyThatItemSelected(ThemeMode initial, string selectedText) {
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector(initial);

        string[] pressed = new[] { "跟隨系統", "淺色", "深色" }.Where(text => cut.FindToggleItem(text).IsPressed()).ToArray();

        Assert.That(pressed, Is.EqualTo(new[] { selectedText }));
    }

    [Test]
    public void Render_Always_ShowsThreeItemsInOrder() {
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector();

        string[] texts = cut.FindAll("[role=checkbox]").Select(item => item.TextContent.Trim()).ToArray();

        Assert.That(texts, Is.EqualTo(new[] { "跟隨系統", "淺色", "深色" }));
    }

    [Test]
    public void Render_Always_DoesNotRenderSelect() {
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector();

        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.FindAll(".mud-select"), Is.Empty);
            Assert.That(cut.FindAll("[role=combobox]"), Is.Empty);
        }
    }

    [TestCase(ThemeMode.System, "淺色", ThemeMode.Light)]
    [TestCase(ThemeMode.Light, "深色", ThemeMode.Dark)]
    [TestCase(ThemeMode.Dark, "跟隨系統", ThemeMode.System)]
    public void Click_DifferentMode_SavesOnceAndUpdatesSelection(ThemeMode initial, string itemText, ThemeMode expected) {
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector(initial);

        cut.FindToggleItem(itemText).Click();

        cut.WaitForState(() => cut.FindToggleItem(itemText).IsPressed());
        using (Assert.EnterMultipleScope()) {
            Assert.That(service.Mode, Is.EqualTo(expected));
            Assert.That(cut.FindToggleItem(itemText).IsPressed(), Is.True);
        }
        store.Received(1).SaveAsync(expected, Arg.Any<CancellationToken>());
    }

    [Test]
    public void Click_CurrentMode_DoesNotSave() {
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector(ThemeMode.Light);

        cut.FindToggleItem("淺色").Click();

        store.DidNotReceiveWithAnyArgs().SaveAsync(default, default);
    }

    [Test]
    public async Task SetModeAsync_AfterRender_UpdatesDisplay() {
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector(ThemeMode.System);

        await cut.InvokeAsync(() => service.SetModeAsync(ThemeMode.Dark));

        cut.WaitForState(() => cut.FindToggleItem("深色").IsPressed());
        Assert.That(cut.FindToggleItem("深色").IsPressed(), Is.True);
    }

    [Test]
    public void Click_SaveThrows_ShowsFixedMessageAndKeepsNewSelection() {
        store.SaveAsync(Arg.Any<ThemeMode>(), Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("access denied to secret path"));
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector(ThemeMode.System);

        cut.FindToggleItem("深色").Click();

        cut.WaitForState(() => cut.GetVisibleText().Contains("無法儲存主題設定。"));
        using (Assert.EnterMultipleScope()) {
            Assert.That(cut.GetVisibleText(), Does.Contain("無法儲存主題設定。"));
            Assert.That(cut.GetVisibleText(), Does.Not.Contain("secret"));
            Assert.That(cut.FindToggleItem("深色").IsPressed(), Is.True);
        }
    }

    [Test]
    public void Click_SaveSucceedsAfterFailure_HidesMessage() {
        store.SaveAsync(ThemeMode.Dark, Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("fail"));
        IRenderedComponent<ThemeModeSelector> cut = RenderSelector(ThemeMode.System);
        cut.FindToggleItem("深色").Click();
        cut.WaitForState(() => cut.GetVisibleText().Contains("無法儲存主題設定。"));

        cut.FindToggleItem("淺色").Click();

        cut.WaitForState(() => !cut.GetVisibleText().Contains("無法儲存主題設定。"));
        Assert.That(cut.GetVisibleText(), Does.Not.Contain("無法儲存主題設定。"));
    }

    private static string GetGroupName(IRenderedComponent<ThemeModeSelector> cut) {
        IElement group = cut.Find("[role=group][aria-labelledby]");
        string labelId = group.GetAttribute("aria-labelledby")!;
        return cut.Find($"[id='{labelId}']").TextContent.Trim();
    }

    private IRenderedComponent<ThemeModeSelector> RenderSelector(ThemeMode initial = ThemeMode.System, string? label = null) {
        store.Load().Returns(initial);
        service = new ThemeService(store);
        Context.Services.AddSingleton(service);

        return Context.Render<ThemeModeSelector>(parameters => {
            if (label is not null) {
                parameters.Add(p => p.Label, label);
            }
        });
    }
}
