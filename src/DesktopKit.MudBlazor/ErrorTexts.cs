using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 錯誤畫面顯示的固定文字，依 UI 語系從資源讀取。
/// </summary>
internal static class ErrorTexts {
    private static readonly DesktopKitStringLocalizer<MudBlazorTextResources> Localizer = new();

    public static string Title => Localizer["ErrorTexts.Title"];

    public static string Retry => Localizer["ErrorTexts.Retry"];
}
