namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 顯示缺少 WebView2 Runtime 的提示。
/// </summary>
internal interface IRuntimeMissingPresenter {
    void Show(string title, string text);
}
