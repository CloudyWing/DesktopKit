using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 關於與診斷區塊顯示的固定文字，依 UI 語系從資源讀取。
/// </summary>
internal static class AboutTexts {
    private static readonly DesktopKitStringLocalizer<MudBlazorTextResources> Localizer = new();

    public static string VersionLabel => Localizer["AboutTexts.VersionLabel"];

    public static string CopyButtonText => Localizer["AboutTexts.CopyButtonText"];

    public static string OpenLogsButtonText => Localizer["AboutTexts.OpenLogsButtonText"];

    public static string DiagnosticsTitle => Localizer["AboutTexts.DiagnosticsTitle"];

    public static string DiagnosticsDescription => Localizer["AboutTexts.DiagnosticsDescription"];

    public static string NoticesTitle => Localizer["AboutTexts.NoticesTitle"];

    public static string NoticesDescription => Localizer["AboutTexts.NoticesDescription"];

    public static string ExpandAllText => Localizer["AboutTexts.ExpandAllText"];

    public static string CollapseAllText => Localizer["AboutTexts.CollapseAllText"];

    public static string VersionChipFormat => Localizer["AboutTexts.VersionChipFormat"];

    public static string NoLogDirectoryText => Localizer["AboutTexts.NoLogDirectoryText"];

    public static string CopiedMessage => Localizer["AboutTexts.CopiedMessage"];

    public static string CopyFailedMessage => Localizer["AboutTexts.CopyFailedMessage"];

    public static string OpenedMessageFormat => Localizer["AboutTexts.OpenedMessageFormat"];

    public static string CreatedAndOpenedMessageFormat => Localizer["AboutTexts.CreatedAndOpenedMessageFormat"];

    public static string CreateFailedMessage => Localizer["AboutTexts.CreateFailedMessage"];

    public static string OpenFailedMessage => Localizer["AboutTexts.OpenFailedMessage"];

    public static string OpenRejectedMessage => Localizer["AboutTexts.OpenRejectedMessage"];

    public static string OpenNotFoundMessage => Localizer["AboutTexts.OpenNotFoundMessage"];

    public static string OpenDataDirectoryButtonText => Localizer["AboutTexts.OpenDataDirectoryButtonText"];

    public static string DataDirectoryOpenedMessageFormat => Localizer["AboutTexts.DataDirectoryOpenedMessageFormat"];

    public static string DataDirectoryOpenFailedMessage => Localizer["AboutTexts.DataDirectoryOpenFailedMessage"];

    public static string DataDirectoryOpenRejectedMessage => Localizer["AboutTexts.DataDirectoryOpenRejectedMessage"];

    public static string DataDirectoryOpenNotFoundMessage => Localizer["AboutTexts.DataDirectoryOpenNotFoundMessage"];
}
