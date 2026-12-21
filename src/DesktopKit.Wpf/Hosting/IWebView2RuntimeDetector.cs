namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 偵測 WebView2 Runtime 的版本，讓流程可在不依賴真實環境的情況下驗證。
/// </summary>
internal interface IWebView2RuntimeDetector {
    /// <summary>
    /// 取得可用的 Runtime 版本字串。
    /// </summary>
    /// <returns>版本字串；缺少 Runtime 時為 <see langword="null" />。</returns>
    string? GetAvailableVersion();
}
