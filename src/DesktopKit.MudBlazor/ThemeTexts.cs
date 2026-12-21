using CloudyWing.DesktopKit.Core;
using global::MudBlazor;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 主題元件顯示的固定文字，依 UI 語系從資源讀取。
/// </summary>
internal static class ThemeTexts {
    private static readonly DesktopKitStringLocalizer<MudBlazorTextResources> Localizer = new();

    public static string DefaultLabel => Localizer["ThemeTexts.DefaultLabel"];

    public static string System => Localizer["ThemeTexts.System"];

    public static string Light => Localizer["ThemeTexts.Light"];

    public static string Dark => Localizer["ThemeTexts.Dark"];

    public static string MenuLabelFormat => Localizer["ThemeTexts.MenuLabelFormat"];

    public static string AppearanceTitle => Localizer["ThemeTexts.AppearanceTitle"];

    public static string AppearanceDescription => Localizer["ThemeTexts.AppearanceDescription"];

    public static string SaveErrorMessage => Localizer["ThemeTexts.SaveErrorMessage"];

    public static string GetModeText(ThemeMode mode) {
        return mode switch {
            ThemeMode.System => System,
            ThemeMode.Light => Light,
            ThemeMode.Dark => Dark,
            _ => ""
        };
    }

    public static string GetModeIcon(ThemeMode mode) {
        return mode switch {
            ThemeMode.System => Icons.Material.Filled.BrightnessAuto,
            ThemeMode.Light => Icons.Material.Filled.LightMode,
            ThemeMode.Dark => Icons.Material.Filled.DarkMode,
            _ => ""
        };
    }
}
