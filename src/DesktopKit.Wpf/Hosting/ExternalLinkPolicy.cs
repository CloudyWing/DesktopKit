namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 依連結的來源與設定決定如何載入，不涉及 WebView 控制項，供單元測試直接驗證。
/// </summary>
internal static class ExternalLinkPolicy {
    internal static LinkDecision Decide(Uri url, bool isAppOrigin, ExternalLinkMode mode) {
        ArgumentNullException.ThrowIfNull(url);

        // App 自身網域的導覽不受外部連結設定影響。
        if (isAppOrigin) {
            return LinkDecision.OpenInWebView;
        }

        return mode switch {
            ExternalLinkMode.Cancel => LinkDecision.CancelLoad,
            ExternalLinkMode.OpenInWebView => LinkDecision.OpenInWebView,
            ExternalLinkMode.OpenInDefaultBrowser => IsWebUrl(url) ? LinkDecision.OpenExternally : LinkDecision.CancelLoad,
            _ => LinkDecision.CancelLoad
        };
    }

    // 只有 http 與 https 交給瀏覽器；其他通訊協定交給 shell 開啟有任意程式啟動的風險，因此取消。
    private static bool IsWebUrl(Uri url) {
        return url.IsAbsoluteUri
            && (url.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || url.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            );
    }
}
