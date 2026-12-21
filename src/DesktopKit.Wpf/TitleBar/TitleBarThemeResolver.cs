namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 把標題列的設定與系統深淺色解析為是否使用深色。
/// </summary>
internal static class TitleBarThemeResolver {
    internal static bool Resolve(TitleBarTheme theme, bool systemIsDark) {
        return theme switch {
            TitleBarTheme.Dark => true,
            TitleBarTheme.Light => false,
            _ => systemIsDark
        };
    }
}
