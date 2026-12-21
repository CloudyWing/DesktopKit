namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 依作業系統組建編號決定依序嘗試的 DWM 深色標題列屬性。
/// </summary>
internal static class TitleBarAttributePlan {
    // 官方文件載明 DWMWA_USE_IMMERSIVE_DARK_MODE（20）自 Windows 11 組建 22000 起支援。
    internal const int ImmersiveDarkMode = 20;

    // 未載於官方文件，Windows 10 組建 17763 至 18984 使用的舊值，列為相容作法。
    internal const int ImmersiveDarkModeLegacy = 19;

    internal const int MinimumBuild = 17763;
    internal const int Windows11Build = 22000;

    internal static IReadOnlyList<int> GetCandidates(int osBuild) {
        if (osBuild < MinimumBuild) {
            return [];
        }

        return osBuild < Windows11Build ? [ImmersiveDarkMode, ImmersiveDarkModeLegacy] : [ImmersiveDarkMode];
    }
}
