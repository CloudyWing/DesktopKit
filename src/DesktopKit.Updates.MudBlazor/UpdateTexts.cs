using System.Globalization;
using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Updates.MudBlazor;

/// <summary>
/// 更新元件顯示的預設文字，依 UI 語系從資源讀取。格式字串中的 <c>{0}</c> 為版本字串，前綴 <c>v</c> 寫在格式內。
/// </summary>
internal static class UpdateTexts {
    private static readonly DesktopKitStringLocalizer<UpdateComponentTextResources> Localizer = new();

    public static string DefaultTitle => Localizer["UpdateTexts.DefaultTitle"];

    public static string DefaultDescription => Localizer["UpdateTexts.DefaultDescription"];

    public static string DefaultDescriptionWithoutDownloadMode => Localizer["UpdateTexts.DefaultDescriptionWithoutDownloadMode"];

    public static string AutoCheckLabel => Localizer["UpdateTexts.AutoCheckLabel"];

    public static string ModeLegend => Localizer["UpdateTexts.ModeLegend"];

    public static string AutomaticModeText => Localizer["UpdateTexts.AutomaticModeText"];

    public static string ManualModeText => Localizer["UpdateTexts.ManualModeText"];

    public static string CheckButton => Localizer["UpdateTexts.CheckButton"];

    public static string DownloadButton => Localizer["UpdateTexts.DownloadButton"];

    public static string DismissButton => Localizer["UpdateTexts.DismissButton"];

    public static string CancelDownloadButton => Localizer["UpdateTexts.CancelDownloadButton"];

    public static string ApplyButton => Localizer["UpdateTexts.ApplyButton"];

    public static string RestartingText => Localizer["UpdateTexts.RestartingText"];

    public static string ReleaseNotesTitle => Localizer["UpdateTexts.ReleaseNotesTitle"];

    public static string CurrentVersionFormat => Localizer["UpdateTexts.CurrentVersionFormat"];

    public static string DismissedMessage => Localizer["UpdateTexts.DismissedMessage"];

    public static string DownloadCancelledMessage => Localizer["UpdateTexts.DownloadCancelledMessage"];

    public static string UpToDateTextFormat => Localizer["UpdateTexts.UpToDateTextFormat"];

    public static string AvailableTitleFormat => Localizer["UpdateTexts.AvailableTitleFormat"];

    public static string ManualModeHint => Localizer["UpdateTexts.ManualModeHint"];

    public static string DownloadCancelledHint => Localizer["UpdateTexts.DownloadCancelledHint"];

    public static string DownloadProgressFormat => Localizer["UpdateTexts.DownloadProgressFormat"];

    public static string ReadyTitleFormat => Localizer["UpdateTexts.ReadyTitleFormat"];

    public static string ReadyDescription => Localizer["UpdateTexts.ReadyDescription"];

    public static string ApplyCancelledPrefix => Localizer["UpdateTexts.ApplyCancelledPrefix"];

    public static string ReadyIndicatorLabelFormat => Localizer["UpdateTexts.ReadyIndicatorLabelFormat"];

    public static string ReadyIndicatorAriaLabelFormat => Localizer["UpdateTexts.ReadyIndicatorAriaLabelFormat"];

    public static string DownloadProgressLabel => Localizer["UpdateTexts.DownloadProgressLabel"];

    public static string ReadyIndicatorLabelFallback => Localizer["UpdateTexts.ReadyIndicatorLabelFallback"];

    public static string AvailableIndicatorLabelFormat => Localizer["UpdateTexts.AvailableIndicatorLabelFormat"];

    public static string AvailableIndicatorLabelFallback => Localizer["UpdateTexts.AvailableIndicatorLabelFallback"];

    // 版本為 null 或空白時使用的內部文字，不提供參數覆寫。
    private static string UpToDateFallback => Localizer["UpdateTexts.UpToDateFallback"];

    private static string AvailableTitleFallback => Localizer["UpdateTexts.AvailableTitleFallback"];

    private static string ReadyTitleFallback => Localizer["UpdateTexts.ReadyTitleFallback"];

    private static string NotInstalledStatus => Localizer["UpdateTexts.NotInstalledStatus"];

    private static string ManagedByStoreStatus => Localizer["UpdateTexts.ManagedByStoreStatus"];

    private static string IdleStatus => Localizer["UpdateTexts.IdleStatus"];

    private static string CheckingStatus => Localizer["UpdateTexts.CheckingStatus"];

    private static string ApplyingStatus => Localizer["UpdateTexts.ApplyingStatus"];

    private static string CheckFailedPrefix => Localizer["UpdateTexts.CheckFailedPrefix"];

    private static string DownloadFailedPrefix => Localizer["UpdateTexts.DownloadFailedPrefix"];

    private static string FailedPrefix => Localizer["UpdateTexts.FailedPrefix"];

    private static string PrefixedReasonFormat => Localizer["UpdateTexts.PrefixedReasonFormat"];

    public static string GetStatus(UpdateState state) {
        return state.Phase switch {
            UpdatePhase.NotInstalled => NotInstalledStatus,
            UpdatePhase.ManagedByStore => ManagedByStoreStatus,
            UpdatePhase.Idle => IdleStatus,
            UpdatePhase.Checking => CheckingStatus,
            UpdatePhase.UpToDate => FormatVersioned(UpToDateTextFormat, state.CurrentVersion, UpToDateFallback),
            UpdatePhase.Available => FormatVersioned(AvailableTitleFormat, state.AvailableVersion, AvailableTitleFallback),
            UpdatePhase.Downloading => FormatVersioned(DownloadProgressFormat, state.AvailableVersion, DownloadProgressLabel),
            UpdatePhase.Ready => FormatVersioned(ReadyTitleFormat, state.AvailableVersion, ReadyTitleFallback),
            UpdatePhase.Applying => ApplyingStatus,
            UpdatePhase.Failed => GetFailed(state),
            _ => ""
        };
    }

    public static string FormatVersioned(string format, string? version, string fallback) {
        return string.IsNullOrWhiteSpace(version) ? fallback : string.Format(CultureInfo.CurrentCulture, format, version);
    }

    public static string GetApplyCancelled(string prefix, string? reason) {
        return string.IsNullOrWhiteSpace(reason)
            ? prefix
            : string.Format(CultureInfo.CurrentCulture, PrefixedReasonFormat, prefix, reason);
    }

    public static bool CanCheck(UpdatePhase phase) {
        return phase is UpdatePhase.Idle or UpdatePhase.UpToDate or UpdatePhase.Failed;
    }

    // 依服務明確設定的失敗類型選用前綴；類型不明（例如呼叫端自行建立的狀態）時使用不指明步驟的前綴。
    private static string GetFailed(UpdateState state) {
        string prefix = state.FailureKind switch {
            UpdateFailureKind.Check => CheckFailedPrefix,
            UpdateFailureKind.Download => DownloadFailedPrefix,
            _ => FailedPrefix
        };
        return GetApplyCancelled(prefix, state.FailureReason);
    }
}
