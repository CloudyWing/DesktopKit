using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Bunit;
using CloudyWing.DesktopKit.Tests.Support;
using MudBlazor;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Theme;

[TestFixture]
public sealed class TouchTargetStyleTests : ComponentTestFixture {
    private const string DaySelector = ".mud-picker-calendar .mud-day";
    private const string ChipCloseSelector = ".mud-chip .mud-chip-close-button";
    private const string SwitchSelector = ".mud-switch .mud-switch-base";
    private const string ClearButtonSelector = ".mud-input .mud-input-clear-button";

    [Test]
    public void Stylesheet_Override_ResetsMinimumSizeAfterTouchTargetRule() {
        List<(string[] Selectors, string[] Declarations)> rules = ReadStyleRules();

        int touchTarget = rules.FindIndex(rule => rule.Selectors.Contains(".mud-icon-button")
            && rule.Declarations.Contains("min-height:44px")
        );
        int overrideRule = rules.FindIndex(rule =>
            rule.Selectors.SequenceEqual([DaySelector, ChipCloseSelector, SwitchSelector, ClearButtonSelector])
        );

        Assert.That(touchTarget, Is.GreaterThanOrEqualTo(0));
        Assert.That(overrideRule, Is.GreaterThan(touchTarget));
        Assert.That(rules[overrideRule].Declarations, Is.EquivalentTo(new[] { "min-width:0", "min-height:0" }));
    }

    [Test]
    public void DaySelector_StaticDatePicker_MatchesEveryDayButton() {
        RenderPopoverProvider();
        IRenderedComponent<MudDatePicker> cut = Context.Render<MudDatePicker>(parameters => parameters
            .Add(p => p.PickerVariant, PickerVariant.Static)
            .Add(p => p.PickerMonth, new DateTime(2021, 2, 1))
        );

        IReadOnlyList<IElement> buttons = cut.FindAll(".mud-picker-calendar button");

        // 2021 年 2 月有 28 天。
        using (Assert.EnterMultipleScope()) {
            Assert.That(buttons, Has.Count.GreaterThanOrEqualTo(28));
            Assert.That(cut.FindAll(DaySelector).Where(element => element.LocalName == "button").Count(), Is.EqualTo(buttons.Count));
        }
    }

    [Test]
    public void ChipCloseSelector_ClosableChip_MatchesCloseButton() {
        IRenderedComponent<MudChip<string>> cut = Context.Render<MudChip<string>>(parameters => parameters
            .Add(p => p.Text, "標籤")
            .Add(p => p.OnClose, _ => { })
        );

        IReadOnlyList<IElement> buttons = cut.FindAll(".mud-chip button");

        using (Assert.EnterMultipleScope()) {
            Assert.That(buttons, Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(ChipCloseSelector), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void SwitchSelector_Switch_MatchesThumbButton() {
        IRenderedComponent<MudSwitch<bool>> cut = Context.Render<MudSwitch<bool>>();

        IReadOnlyList<IElement> buttons = cut.FindAll(".mud-button-root, .mud-icon-button");

        using (Assert.EnterMultipleScope()) {
            Assert.That(buttons, Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(SwitchSelector), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void ClearButtonSelector_ClearableTextField_MatchesClearButton() {
        RenderPopoverProvider();
        IRenderedComponent<MudTextField<string>> cut = Context.Render<MudTextField<string>>(parameters => parameters
            .Add(p => p.Clearable, true)
            .Add(p => p.Value, "文字")
        );

        IReadOnlyList<IElement> buttons = cut.FindAll("button");

        using (Assert.EnterMultipleScope()) {
            Assert.That(buttons, Has.Count.EqualTo(1));
            Assert.That(cut.FindAll(ClearButtonSelector), Has.Count.EqualTo(1));
        }
    }

    private static List<(string[] Selectors, string[] Declarations)> ReadStyleRules() {
        string css = Regex.Replace(File.ReadAllText(FindStylesheet()), @"/\*.*?\*/", "", RegexOptions.Singleline);

        return [.. Regex.Matches(css, @"(?<selectors>[^{}]+)\{(?<body>[^{}]*)\}").Select(match => (
            Split(match.Groups["selectors"].Value, ','),
            Split(match.Groups["body"].Value, ';').Select(declaration => declaration.Replace(" ", "")).ToArray()
        ))];
    }

    private static string[] Split(string value, char separator) {
        return value.Split(separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }

    private static string FindStylesheet() {
        DirectoryInfo? directory = new(NUnit.Framework.TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DesktopKit.slnx"))) {
            directory = directory.Parent;
        }

        Assert.That(directory, Is.Not.Null, "找不到 DesktopKit.slnx。");
        return Path.Combine(directory!.FullName, "src", "DesktopKit.MudBlazor", "wwwroot", "desktopkit.css");
    }
}
