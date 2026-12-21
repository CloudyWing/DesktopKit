using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 讀取 Windows 的「應用程式模式」是否為深色。
/// </summary>
internal static partial class SystemThemeReader {
    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeName = "AppsUseLightTheme";

    /// <summary>
    /// 判斷登錄值是否代表深色：只有整數 <c>0</c> 為深色，其餘（<c>1</c>、缺值、非整數、其他數值）為淺色。
    /// </summary>
    internal static bool IsDarkFromRegistryValue(object? value) {
        return value is int number && number == 0;
    }

    /// <summary>
    /// 讀取目前的應用程式模式，讀取失敗時視為淺色並記錄。
    /// </summary>
    internal static bool ReadIsDark(ILogger logger) {
        try {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);
            return IsDarkFromRegistryValue(key?.GetValue(AppsUseLightThemeName));
        } catch (Exception exception) {
            LogReadFailed(logger, exception);
            return false;
        }
    }

    [LoggerMessage(EventId = 4703, Level = LogLevel.Warning, Message = "讀取系統的應用程式深淺色設定失敗，視為淺色。")]
    private static partial void LogReadFailed(ILogger logger, Exception exception);
}
