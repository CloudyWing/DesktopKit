using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// WPF 層顯示給使用者的預設提示文字，依 UI 語系從資源讀取。
/// 這些文字可能在 DI 容器建立之前使用，因此不經 DI 解析 localizer。
/// </summary>
internal static class WpfTexts {
    private static readonly DesktopKitStringLocalizer<WpfTextResources> Localizer = new();

    public static string WebView2RuntimeTitle => Localizer["WpfTexts.WebView2RuntimeTitle"];

    public static string WebView2RuntimeMessage => Localizer["WpfTexts.WebView2RuntimeMessage"];

    public static string WebView2RuntimeDownloadFormat => Localizer["WpfTexts.WebView2RuntimeDownloadFormat"];

    public static string SingleInstanceTimedOutFormat => Localizer["WpfTexts.SingleInstanceTimedOutFormat"];

    public static string StartupFailureTitle => Localizer["WpfTexts.StartupFailureTitle"];

    public static string StartupFailureMessage => Localizer["WpfTexts.StartupFailureMessage"];

    public static string StartupTimedOutMessage => Localizer["WpfTexts.StartupTimedOutMessage"];

    public static string GlobalErrorTitle => Localizer["WpfTexts.GlobalErrorTitle"];

    public static string GlobalErrorMessage => Localizer["WpfTexts.GlobalErrorMessage"];

    public static string ShutdownTimedOutMessage => Localizer["WpfTexts.ShutdownTimedOutMessage"];

    public static string ShutdownFailedMessage => Localizer["WpfTexts.ShutdownFailedMessage"];

    public static string TrayUnavailableMessage => Localizer["WpfTexts.TrayUnavailableMessage"];

    public static string TrayOpen => Localizer["WpfTexts.TrayOpen"];

    public static string TrayExit => Localizer["WpfTexts.TrayExit"];
}
