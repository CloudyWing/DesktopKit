using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf.Tests.Localization.ThirdLanguage;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Localization;

[TestFixture]
public sealed partial class WpfTextLocalizationTests {
    private static readonly CultureInfo TraditionalChinese = CultureInfo.GetCultureInfo("zh-Hant");

    [Test]
    [SetUICulture("en-US")]
    public void Options_EnglishUICulture_DefaultTextsAreEnglishAndValid() {
        StartupGuardOptions startupGuard = new();
        GlobalExceptionOptions globalException = new();
        WindowCloseOptions windowClose = new();
        TrayIconOptions tray = new();
        WebView2RuntimeOptions webView2 = new();

        string[] texts = [
            startupGuard.FailureTitle,
            startupGuard.FailureMessage,
            startupGuard.TimedOutMessage,
            WpfTexts.GlobalErrorTitle,
            WpfTexts.GlobalErrorMessage,
            WpfTexts.ShutdownTimedOutMessage,
            WpfTexts.ShutdownFailedMessage,
            WpfTexts.TrayUnavailableMessage,
            WpfTexts.TrayOpen,
            WpfTexts.TrayExit,
            webView2.Title,
            webView2.Message
        ];

        using (Assert.EnterMultipleScope()) {
            Assert.That(texts.Where(text => string.IsNullOrWhiteSpace(text) || ContainsCjk(text)), Is.Empty);
            Assert.That(WpfTexts.TrayOpen, Is.EqualTo("Open"));
            Assert.That(WpfTexts.TrayExit, Is.EqualTo("Exit"));
            Assert.That(
                new[] { globalException.ErrorTitle, globalException.ErrorMessage, windowClose.ShutdownTimedOutMessage, tray.OpenText, tray.ExitText },
                Is.All.Null
            );
            Assert.DoesNotThrow(startupGuard.Validate);
            Assert.DoesNotThrow(windowClose.Validate);
        }
    }

    [Test]
    [SetUICulture("ja-JP")]
    public void Options_AppAddedLanguage_UsesAppTextAndFallsBackToEnglish() {
        DesktopKitLocalization.AddResourceSource(typeof(WpfThirdLanguageTextResources));

        using (Assert.EnterMultipleScope()) {
            Assert.That(WpfTexts.TrayOpen, Is.EqualTo("開く"));
            Assert.That(WpfTexts.TrayExit, Is.EqualTo("Exit"));
        }
    }

    [Test]
    public void Options_TraditionalChineseUICulture_DefaultTextsAreUnchanged() {
        StartupGuardOptions startupGuard = new();
        GlobalExceptionOptions globalException = new();
        WindowCloseOptions windowClose = new();
        TrayIconOptions tray = new();
        WebView2RuntimeOptions webView2 = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(startupGuard.FailureTitle, Is.EqualTo("無法啟動"));
            Assert.That(startupGuard.FailureMessage, Is.EqualTo("應用程式啟動失敗，請稍後再試一次。"));
            Assert.That(startupGuard.TimedOutMessage, Is.EqualTo("應用程式啟動逾時，請稍後再試一次。"));
            Assert.That(WpfTexts.GlobalErrorTitle, Is.EqualTo("發生未預期的錯誤"));
            Assert.That(WpfTexts.GlobalErrorMessage, Is.EqualTo("程式發生未預期的錯誤，即將關閉。"));
            Assert.That(WpfTexts.ShutdownTimedOutMessage, Is.EqualTo("背景作業尚未完成，請稍後再試一次關閉。"));
            Assert.That(WpfTexts.ShutdownFailedMessage, Is.EqualTo("無法完成關閉前的背景作業，請稍後再試一次。"));
            Assert.That(WpfTexts.TrayUnavailableMessage, Is.EqualTo("無法顯示系統匣圖示，視窗仍保持開啟。"));
            Assert.That(WpfTexts.TrayOpen, Is.EqualTo("開啟"));
            Assert.That(WpfTexts.TrayExit, Is.EqualTo("結束"));
            Assert.That(webView2.Title, Is.EqualTo("缺少 WebView2 Runtime"));
            Assert.That(
                webView2.Message,
                Is.EqualTo("找不到 Microsoft Edge WebView2 Evergreen Runtime。請先安裝官方 Runtime，再重新啟動應用程式。")
            );
        }
    }

    [Test]
    public void WpfTexts_AfterRuntimeCultureSwitch_ReturnNewLanguageWhileAppTextsStay() {
        TrayIconOptions custom = new() { OpenText = "Show" };
        string before = WpfTexts.TrayOpen;

        DesktopKitLocalization.UICulture = CultureInfo.GetCultureInfo("en-US");
        string after = WpfTexts.TrayOpen;

        using (Assert.EnterMultipleScope()) {
            Assert.That(before, Is.EqualTo("開啟"));
            Assert.That(after, Is.EqualTo("Open"));
            Assert.That(custom.OpenText, Is.EqualTo("Show"));
        }
    }

    [Test]
    public void Options_CustomTexts_TakePrecedenceOverResources() {
        TrayIconOptions tray = new() { OpenText = "Show", ExitText = "Quit" };

        using (Assert.EnterMultipleScope()) {
            Assert.That(tray.OpenText, Is.EqualTo("Show"));
            Assert.That(tray.ExitText, Is.EqualTo("Quit"));
        }
    }

    [Test]
    public void WebView2RuntimeDownloadFormat_TraditionalChinese_MatchesPreviousConcatenation() {
        string text = string.Format(CultureInfo.CurrentCulture, WpfTexts.WebView2RuntimeDownloadFormat, "內文", "https://x.test");

        Assert.That(text, Is.EqualTo("內文\n\n官方下載頁：https://x.test"));
    }

    [Test]
    [SetUICulture("en-US")]
    public void WebView2RuntimeDownloadFormat_English_ContainsMessageAndUrlWithoutCjk() {
        string text = string.Format(CultureInfo.CurrentCulture, WpfTexts.WebView2RuntimeDownloadFormat, "Body", "https://x.test");

        using (Assert.EnterMultipleScope()) {
            Assert.That(text, Does.StartWith("Body\n\n"));
            Assert.That(text, Does.EndWith("https://x.test"));
            Assert.That(ContainsCjk(text), Is.False);
        }
    }

    [Test]
    [SetUICulture("en-US")]
    public void TimedOutMessage_EnglishUICulture_ContainsDisplayNameWithoutCjk() {
        SingleInstanceOptions options = new() {
            AppId = "Test." + Guid.NewGuid().ToString("N"),
            DisplayName = "Sample App"
        };

        using SingleInstanceCoordinator sut = SingleInstanceCoordinator.Create(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.TimedOutMessage, Does.StartWith("Sample App"));
            Assert.That(ContainsCjk(sut.TimedOutMessage), Is.False);
        }
    }

    [Test]
    public void Resources_NeutralAndTraditionalChinese_BothLoadableWithSameKeysAndPlaceholders() {
        Dictionary<string, string> neutral = Load(CultureInfo.InvariantCulture);
        Dictionary<string, string> chinese = Load(TraditionalChinese);

        using (Assert.EnterMultipleScope()) {
            Assert.That(neutral, Is.Not.Empty);
            Assert.That(neutral.Keys.Except(chinese.Keys), Is.Empty);
            Assert.That(chinese.Keys.Except(neutral.Keys), Is.Empty);
            Assert.That(neutral.Keys.Where(key => !key.StartsWith("WpfTexts.", StringComparison.Ordinal)), Is.Empty);
            Assert.That(neutral.Values.Concat(chinese.Values).Where(string.IsNullOrWhiteSpace), Is.Empty);
            Assert.That(neutral.Values.Where(ContainsCjk), Is.Empty);
        }

        foreach (KeyValuePair<string, string> pair in neutral) {
            Assert.That(GetPlaceholders(chinese[pair.Key]), Is.EqualTo(GetPlaceholders(pair.Value)), pair.Key);
        }
    }

    private static bool ContainsCjk(string text) {
        return CjkRegex().IsMatch(text);
    }

    private static string[] GetPlaceholders(string value) {
        return PlaceholderRegex().Matches(value.Replace("{{", "").Replace("}}", ""))
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .Order()
            .ToArray();
    }

    private static Dictionary<string, string> Load(CultureInfo culture) {
        ResourceManager manager = new(typeof(WpfTextResources));
        ResourceSet resourceSet = manager.GetResourceSet(culture, true, false)!;
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        IDictionaryEnumerator enumerator = resourceSet.GetEnumerator();

        while (enumerator.MoveNext()) {
            result.Add((string)enumerator.Key, (string)enumerator.Value!);
        }

        return result;
    }

    [GeneratedRegex(@"\p{IsCJKUnifiedIdeographs}|[\u3000-\u303F\uFF00-\uFFEF]")]
    private static partial Regex CjkRegex();

    [GeneratedRegex(@"\{(\d+)[^{}]*\}")]
    private static partial Regex PlaceholderRegex();
}
