using System.Globalization;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// WebView2 Runtime 檢查的流程，與真實偵測、提示視窗及結束程式分離，供單元測試驗證。
/// </summary>
internal static class RuntimeCheckFlow {
    internal static bool Run(
        IWebView2RuntimeDetector detector,
        IRuntimeMissingPresenter presenter,
        Action<int> exit,
        WebView2RuntimeOptions options
    ) {
        ArgumentNullException.ThrowIfNull(detector);
        ArgumentNullException.ThrowIfNull(presenter);
        ArgumentNullException.ThrowIfNull(exit);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Title);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Message);

        // 偵測擲出缺少 Runtime 以外的例外時原樣擲出，不視為缺少 Runtime，交由全域未處理例外攔截處理。
        string? version = detector.GetAvailableVersion();
        if (version is not null) {
            return true;
        }

        string text = string.IsNullOrWhiteSpace(options.DownloadUrl)
            ? options.Message
            : string.Format(CultureInfo.CurrentCulture, WpfTexts.WebView2RuntimeDownloadFormat, options.Message, options.DownloadUrl);
        presenter.Show(options.Title, text);
        exit(options.ExitCode);
        return false;
    }
}
