using System.Windows;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 啟動時檢查 WebView2 Runtime 是否存在，缺少時提示並結束程式。
/// </summary>
/// <remarks>
/// 建議在建立服務容器與主視窗之前，於 <c>Application.OnStartup</c> 開頭呼叫。
/// 方法回傳 <see langword="false" /> 時，呼叫端必須立即結束 <c>OnStartup</c>。
/// </remarks>
public static class WebView2RuntimeGuard {
    /// <summary>
    /// 確認 WebView2 Runtime 存在。缺少時顯示提示並以 <see cref="WebView2RuntimeOptions.ExitCode" /> 結束程式。
    /// </summary>
    /// <param name="options">提示與結束設定；為 <see langword="null" /> 時使用預設值。</param>
    /// <returns>Runtime 存在時為 <see langword="true" />；否則為 <see langword="false" />，呼叫端應立即返回。</returns>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的標題或內文為空白。</exception>
    public static bool EnsureAvailable(WebView2RuntimeOptions? options = null) {
        return RuntimeCheckFlow.Run(
            new WebView2RuntimeDetector(),
            new MessageBoxRuntimePresenter(),
            Exit,
            options ?? new WebView2RuntimeOptions()
        );
    }

    private static void Exit(int exitCode) {
        // Application 尚未建立時（例如在 Main 內呼叫）無法使用 Shutdown，改用 Environment.Exit，不會執行 finally 與 Dispose。
        Application? application = Application.Current;
        if (application is not null) {
            application.Shutdown(exitCode);
            return;
        }

        Environment.Exit(exitCode);
    }
}
