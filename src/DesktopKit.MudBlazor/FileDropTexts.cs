using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 拖放區元件顯示的固定文字，依 UI 語系從資源讀取。
/// </summary>
internal static class FileDropTexts {
    private static readonly DesktopKitStringLocalizer<MudBlazorTextResources> Localizer = new();

    public static string DefaultText => Localizer["FileDropTexts.DefaultText"];
}
