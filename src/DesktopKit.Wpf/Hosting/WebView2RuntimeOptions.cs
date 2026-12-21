namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 缺少 WebView2 Runtime 時的提示與結束設定，預設文字依 UI 語系。
/// </summary>
public sealed class WebView2RuntimeOptions {
    /// <summary>
    /// 取得或設定提示視窗的標題，不可為空白。
    /// </summary>
    public string Title { get; set; } = WpfTexts.WebView2RuntimeTitle;

    /// <summary>
    /// 取得或設定提示視窗的內文，不可為空白。
    /// </summary>
    public string Message { get; set; } = WpfTexts.WebView2RuntimeMessage;

    /// <summary>
    /// 取得或設定下載頁網址，以純文字附在內文後方。空白時不顯示。
    /// </summary>
    public string DownloadUrl { get; set; } = "https://developer.microsoft.com/microsoft-edge/webview2/";

    /// <summary>
    /// 取得或設定結束程式時使用的結束碼，預設為 -1。
    /// </summary>
    public int ExitCode { get; set; } = -1;
}
