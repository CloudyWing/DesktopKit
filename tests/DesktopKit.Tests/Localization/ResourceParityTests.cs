using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Updates;
using MudBlazorResources = CloudyWing.DesktopKit.MudBlazor.MudBlazorTextResources;
using UpdateComponentResources = CloudyWing.DesktopKit.Updates.MudBlazor.UpdateComponentTextResources;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Localization;

[TestFixture]
public sealed partial class ResourceParityTests {
    private static readonly CultureInfo TraditionalChinese = CultureInfo.GetCultureInfo("zh-Hant");

    private static readonly (Type Marker, string[] KeyPrefixes)[] Sources = [
        (typeof(CoreTextResources), ["PromptTexts.", "DiagnosticTexts."]),
        (typeof(UpdatesTextResources), ["UpdateMessages."]),
        (
            typeof(MudBlazorResources),
            ["AboutTexts.", "ErrorTexts.", "FileDropTexts.", "OperationTexts.", "SettingsTexts.", "ShellTexts.", "ThemeTexts."]
        ),
        (typeof(UpdateComponentResources), ["UpdateTexts."])
    ];

    private static IEnumerable<TestCaseData> SourceCases() {
        foreach ((Type marker, string[] prefixes) in Sources) {
            yield return new TestCaseData(marker, prefixes).SetArgDisplayNames(marker.Name);
        }
    }

    [TestCaseSource(nameof(SourceCases))]
    public void Resources_NeutralAndTraditionalChinese_BothLoadable(Type marker, string[] keyPrefixes) {
        ResourceManager manager = new(marker);

        using (Assert.EnterMultipleScope()) {
            Assert.That(manager.GetResourceSet(CultureInfo.InvariantCulture, true, false), Is.Not.Null);
            Assert.That(manager.GetResourceSet(TraditionalChinese, true, false), Is.Not.Null);
        }
    }

    [TestCaseSource(nameof(SourceCases))]
    public void Resources_KeySets_AreIdentical(Type marker, string[] keyPrefixes) {
        Dictionary<string, string> neutral = Load(marker, CultureInfo.InvariantCulture);
        Dictionary<string, string> chinese = Load(marker, TraditionalChinese);

        using (Assert.EnterMultipleScope()) {
            Assert.That(neutral.Keys.Except(chinese.Keys), Is.Empty, "只存在於中性資源的 key");
            Assert.That(chinese.Keys.Except(neutral.Keys), Is.Empty, "只存在於 zh-Hant 資源的 key");
            Assert.That(neutral, Is.Not.Empty);
        }
    }

    [TestCaseSource(nameof(SourceCases))]
    public void Resources_SameKey_HasSamePlaceholders(Type marker, string[] keyPrefixes) {
        Dictionary<string, string> neutral = Load(marker, CultureInfo.InvariantCulture);
        Dictionary<string, string> chinese = Load(marker, TraditionalChinese);

        foreach (KeyValuePair<string, string> pair in neutral) {
            if (!chinese.TryGetValue(pair.Key, out string? chineseValue)) {
                continue;
            }

            Assert.That(GetPlaceholders(chineseValue), Is.EqualTo(GetPlaceholders(pair.Value)), pair.Key);
        }
    }

    [TestCaseSource(nameof(SourceCases))]
    public void Resources_Values_AreNotBlank(Type marker, string[] keyPrefixes) {
        Dictionary<string, string> neutral = Load(marker, CultureInfo.InvariantCulture);
        Dictionary<string, string> chinese = Load(marker, TraditionalChinese);

        using (Assert.EnterMultipleScope()) {
            Assert.That(neutral.Where(pair => string.IsNullOrWhiteSpace(pair.Value)).Select(pair => pair.Key), Is.Empty);
            Assert.That(chinese.Where(pair => string.IsNullOrWhiteSpace(pair.Value)).Select(pair => pair.Key), Is.Empty);
        }
    }

    [TestCaseSource(nameof(SourceCases))]
    public void Resources_Keys_StartWithAccessorClassName(Type marker, string[] keyPrefixes) {
        Dictionary<string, string> neutral = Load(marker, CultureInfo.InvariantCulture);

        Assert.That(
            neutral.Keys.Where(key => !keyPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal))),
            Is.Empty
        );
    }

    [Test]
    public void Resources_AllComponents_KeysAreGloballyUnique() {
        List<string> keys = Sources
            .SelectMany(source => Load(source.Marker, CultureInfo.InvariantCulture).Keys)
            .ToList();

        Assert.That(keys.GroupBy(key => key).Where(group => group.Count() > 1).Select(group => group.Key), Is.Empty);
    }

    [Test]
    public void Resources_NeutralValues_AreEnglishAndTraditionalChineseValuesContainChinese() {
        foreach ((Type marker, _) in Sources) {
            Dictionary<string, string> neutral = Load(marker, CultureInfo.InvariantCulture);
            Dictionary<string, string> chinese = Load(marker, TraditionalChinese);

            foreach (KeyValuePair<string, string> pair in neutral) {
                Assert.That(CjkRegex().IsMatch(pair.Value), Is.False, $"{pair.Key} 的中性值不應含中文");
                // 版本號這類與語言無關的格式（如 v{0}）兩個語系可以相同。
                Assert.That(
                    chinese[pair.Key] == pair.Value || CjkRegex().IsMatch(chinese[pair.Key]),
                    Is.True,
                    $"{pair.Key} 的 zh-Hant 值應含中文，或與中性值相同"
                );
            }
        }
    }

    internal static Dictionary<string, string> Load(Type marker, CultureInfo culture) {
        ResourceManager manager = new(marker);
        ResourceSet resourceSet = manager.GetResourceSet(culture, true, false)!;
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        IDictionaryEnumerator enumerator = resourceSet.GetEnumerator();

        while (enumerator.MoveNext()) {
            result.Add((string)enumerator.Key, (string)enumerator.Value!);
        }

        return result;
    }

    private static string[] GetPlaceholders(string value) {
        return PlaceholderRegex().Matches(value.Replace("{{", "").Replace("}}", ""))
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .Order()
            .ToArray();
    }

    [GeneratedRegex(@"\{(\d+)[^{}]*\}")]
    private static partial Regex PlaceholderRegex();

    [GeneratedRegex(@"\p{IsCJKUnifiedIdeographs}|[\u3000-\u303F\uFF00-\uFFEF]")]
    private static partial Regex CjkRegex();
}
