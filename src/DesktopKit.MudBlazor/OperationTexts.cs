using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 作業指示與進度元件顯示的固定文字，依 UI 語系從資源讀取。
/// </summary>
internal static class OperationTexts {
    private static readonly DesktopKitStringLocalizer<MudBlazorTextResources> Localizer = new();

    public static string UnnamedText => Localizer["OperationTexts.UnnamedText"];

    public static string MultipleTextFormat => Localizer["OperationTexts.MultipleTextFormat"];

    public static string CancelText => Localizer["OperationTexts.CancelText"];

    public static string CancellingText => Localizer["OperationTexts.CancellingText"];

    public static string IndeterminateText => Localizer["OperationTexts.IndeterminateText"];

    public static string EmptyText => Localizer["OperationTexts.EmptyText"];
}
