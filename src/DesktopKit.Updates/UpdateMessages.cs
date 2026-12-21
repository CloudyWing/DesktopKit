using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 顯示給使用者的更新相關文字，依 UI 語系從資源讀取。例外細節只寫入記錄，不出現在這些文字中。
/// </summary>
internal static class UpdateMessages {
    private static readonly DesktopKitStringLocalizer<UpdatesTextResources> Localizer = new();

    public static string InvalidSource => Localizer["UpdateMessages.InvalidSource"];

    public static string FeedProviderFailed => Localizer["UpdateMessages.FeedProviderFailed"];

    public static string CheckFailed => Localizer["UpdateMessages.CheckFailed"];

    public static string DownloadFailed => Localizer["UpdateMessages.DownloadFailed"];

    public static string SourceChanged => Localizer["UpdateMessages.SourceChanged"];

    public static string ApplyTimedOut => Localizer["UpdateMessages.ApplyTimedOut"];

    public static string HookFailed => Localizer["UpdateMessages.HookFailed"];

    public static string ApplyFailed => Localizer["UpdateMessages.ApplyFailed"];

    public static string GateBusyReason => Localizer["UpdateMessages.GateBusyReason"];

    public static string GateClosingReason => Localizer["UpdateMessages.GateClosingReason"];
}
