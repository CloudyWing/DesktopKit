using System.Globalization;
using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Sample.Localization;

/// <summary>
/// 範例 App 可選的介面語言。
/// </summary>
public enum SampleLanguage {
    /// <summary>
    /// 跟隨 Windows 的顯示語言。
    /// </summary>
    System,

    /// <summary>
    /// 正體中文。
    /// </summary>
    TraditionalChinese,

    /// <summary>
    /// 英文。
    /// </summary>
    English
}

/// <summary>
/// <see cref="SampleLanguage" /> 與 <see cref="CultureInfo" /> 的轉換。
/// </summary>
public static class SampleLanguageExtensions {
    /// <summary>
    /// 取得語言對應的文化特性。
    /// </summary>
    /// <param name="language">範例 App 的介面語言。</param>
    /// <returns>對應的文化特性；<see cref="SampleLanguage.System" /> 為 <see langword="null" />，代表跟隨系統。</returns>
    public static CultureInfo? ToCulture(this SampleLanguage language) {
        return language switch {
            SampleLanguage.TraditionalChinese => CultureInfo.GetCultureInfo("zh-TW"),
            SampleLanguage.English => CultureInfo.GetCultureInfo("en-US"),
            _ => null
        };
    }

    /// <summary>
    /// 取得文化特性對應的語言。
    /// </summary>
    /// <param name="culture">已選擇的文化特性；<see langword="null" /> 代表跟隨系統。</param>
    /// <returns>對應的語言；無法對應時為 <see cref="SampleLanguage.System" />。</returns>
    public static SampleLanguage FromCulture(CultureInfo? culture) {
        if (culture is null) {
            return SampleLanguage.System;
        }

        return culture.TwoLetterISOLanguageName switch {
            "zh" => SampleLanguage.TraditionalChinese,
            "en" => SampleLanguage.English,
            _ => SampleLanguage.System
        };
    }

    /// <summary>
    /// 取得目前實際生效、應顯示為選取項的語言。
    /// </summary>
    /// <param name="cultureService">介面語言服務。</param>
    /// <returns>
    /// 使用者選擇過語言時為該語言；從未選擇過、App 指定了不同於系統的預設語言時為該預設語言；否則為
    /// <see cref="SampleLanguage.System" />。
    /// </returns>
    public static SampleLanguage GetDisplayedLanguage(this IUICultureService cultureService) {
        ArgumentNullException.ThrowIfNull(cultureService);

        // 使用者從未選擇過、App 指定了不同於系統的預設語言時，SelectedCulture 為 null，
        // 但實際語言是預設語言，選單以預設語言作為選取項。
        CultureInfo? selected = cultureService.SelectedCulture;
        if (selected is null
            && !string.Equals(cultureService.EffectiveCulture.Name, cultureService.SystemCulture.Name, StringComparison.OrdinalIgnoreCase)
        ) {
            return FromCulture(cultureService.EffectiveCulture);
        }

        return FromCulture(selected);
    }
}
