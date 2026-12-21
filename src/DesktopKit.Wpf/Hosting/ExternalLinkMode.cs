namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 指定 WebView 內點擊外部連結時的處理方式。
/// </summary>
public enum ExternalLinkMode {
    /// <summary>
    /// 把 http 與 https 網址交給預設瀏覽器開啟，其他通訊協定一律取消。
    /// </summary>
    OpenInDefaultBrowser,

    /// <summary>
    /// 取消載入，不開啟任何頁面。
    /// </summary>
    Cancel,

    /// <summary>
    /// 在 WebView 內開啟。只適用於完全可信的網址。
    /// </summary>
    OpenInWebView
}
