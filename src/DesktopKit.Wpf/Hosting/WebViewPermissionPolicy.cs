using Microsoft.Web.WebView2.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 決定 WebView 權限請求的結果，與 WebView2 事件分離，供單元測試驗證。
/// </summary>
internal static class WebViewPermissionPolicy {
    /// <summary>
    /// 把 WebView2 的權限種類對應到 <see cref="WebViewPermissions" />，對應表外的種類（含未知與未定義的值）為 <see cref="WebViewPermissions.None" />。
    /// </summary>
    internal static WebViewPermissions ToFlag(CoreWebView2PermissionKind kind) {
        return kind switch {
            CoreWebView2PermissionKind.Microphone => WebViewPermissions.Microphone,
            CoreWebView2PermissionKind.Camera => WebViewPermissions.Camera,
            CoreWebView2PermissionKind.Geolocation => WebViewPermissions.Geolocation,
            CoreWebView2PermissionKind.Notifications => WebViewPermissions.Notifications,
            CoreWebView2PermissionKind.OtherSensors => WebViewPermissions.OtherSensors,
            CoreWebView2PermissionKind.ClipboardRead => WebViewPermissions.ClipboardRead,
            CoreWebView2PermissionKind.MultipleAutomaticDownloads => WebViewPermissions.MultipleAutomaticDownloads,
            CoreWebView2PermissionKind.FileReadWrite => WebViewPermissions.FileReadWrite,
            CoreWebView2PermissionKind.Autoplay => WebViewPermissions.Autoplay,
            CoreWebView2PermissionKind.LocalFonts => WebViewPermissions.LocalFonts,
            CoreWebView2PermissionKind.MidiSystemExclusiveMessages => WebViewPermissions.MidiSystemExclusiveMessages,
            CoreWebView2PermissionKind.WindowManagement => WebViewPermissions.WindowManagement,
            CoreWebView2PermissionKind.PersistentStorage => WebViewPermissions.PersistentStorage,
            CoreWebView2PermissionKind.LocalNetwork => WebViewPermissions.LocalNetwork,
            CoreWebView2PermissionKind.LoopbackNetwork => WebViewPermissions.LoopbackNetwork,
            _ => WebViewPermissions.None
        };
    }

    /// <summary>
    /// 決定權限請求的結果，只會回傳允許或拒絕，永遠不回傳預設，因為預設會讓 WebView2 顯示提示。
    /// </summary>
    internal static CoreWebView2PermissionState Decide(CoreWebView2PermissionKind kind, WebViewPermissions allowed) {
        WebViewPermissions flag = ToFlag(kind);
        return flag != WebViewPermissions.None && (allowed & flag) == flag
            ? CoreWebView2PermissionState.Allow
            : CoreWebView2PermissionState.Deny;
    }
}
