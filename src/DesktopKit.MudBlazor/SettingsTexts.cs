using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 設定區塊的預設文字，依 UI 語系從資源讀取，App 可由各區塊的參數覆寫。
/// </summary>
internal static class SettingsTexts {
    private static readonly DesktopKitStringLocalizer<MudBlazorTextResources> Localizer = new();

    public static string SavingText => Localizer["SettingsTexts.SavingText"];

    public static string CloseBehaviorTitle => Localizer["SettingsTexts.CloseBehaviorTitle"];

    public static string CloseBehaviorDescription => Localizer["SettingsTexts.CloseBehaviorDescription"];

    public static string CloseBehaviorLegend => Localizer["SettingsTexts.CloseBehaviorLegend"];

    public static string StartupTitle => Localizer["SettingsTexts.StartupTitle"];

    public static string StartupDescription => Localizer["SettingsTexts.StartupDescription"];

    public static string StartupEnabledLabel => Localizer["SettingsTexts.StartupEnabledLabel"];

    public static string StartupStartMinimizedLabel => Localizer["SettingsTexts.StartupStartMinimizedLabel"];

    public static string StartupStartMinimizedDisabledHint => Localizer["SettingsTexts.StartupStartMinimizedDisabledHint"];

    public static string StartupDisabledByUser => Localizer["SettingsTexts.StartupDisabledByUser"];

    public static string StartupDisabledByPolicy => Localizer["SettingsTexts.StartupDisabledByPolicy"];
}
