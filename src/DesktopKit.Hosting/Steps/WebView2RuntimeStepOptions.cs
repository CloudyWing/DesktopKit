using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// WebView2 Runtime 檢查步驟的選項。
/// </summary>
public sealed class WebView2RuntimeStepOptions : DesktopAppStepOptions<WebView2RuntimeOptions> {
    /// <summary>
    /// 取得或設定取代預設檢查的委派，回傳 <see langword="false" /> 時入口停止啟動，結束程序由取代者負責，約定與 <see cref="WebView2RuntimeGuard.EnsureAvailable" /> 相同。
    /// </summary>
    public Func<WebView2RuntimeOptions, bool>? Replacement { get; set; }
}
