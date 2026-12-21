using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// App 外殼顯示的固定文字，依 UI 語系從資源讀取。
/// </summary>
internal static class ShellTexts {
    private static readonly DesktopKitStringLocalizer<MudBlazorTextResources> Localizer = new();

    public static string NotFound => Localizer["ShellTexts.NotFound"];

    public static string NavToggleLabel => Localizer["ShellTexts.NavToggleLabel"];

    public static string VersionTextFormat => Localizer["ShellTexts.VersionTextFormat"];

    public static string VersionLabelFormat => Localizer["ShellTexts.VersionLabelFormat"];
}
