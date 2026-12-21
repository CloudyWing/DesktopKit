namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 對話框按鈕的預設文字，依 UI 語系從資源讀取。
/// </summary>
internal static class PromptTexts {
    private static readonly DesktopKitStringLocalizer<CoreTextResources> Localizer = new();

    public static string Confirm => Localizer["PromptTexts.Confirm"];

    public static string Cancel => Localizer["PromptTexts.Cancel"];
}
