using System.Globalization;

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
}
