namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 診斷欄位的標籤文字，依 UI 語系從資源讀取。
/// </summary>
internal static class DiagnosticTexts {
    private static readonly DesktopKitStringLocalizer<CoreTextResources> Localizer = new();

    public static string Version => Localizer["DiagnosticTexts.Version"];

    public static string OperatingSystem => Localizer["DiagnosticTexts.OperatingSystem"];

    public static string DotNetVersion => Localizer["DiagnosticTexts.DotNetVersion"];

    public static string LogDirectory => Localizer["DiagnosticTexts.LogDirectory"];
}
