using Microsoft.Web.WebView2.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 WebView2 的環境 API 偵測 Runtime 版本。
/// </summary>
internal sealed class WebView2RuntimeDetector : IWebView2RuntimeDetector {
    public string? GetAvailableVersion() {
        try {
            return CoreWebView2Environment.GetAvailableBrowserVersionString();
        } catch (WebView2RuntimeNotFoundException) {
            return null;
        }
    }
}
