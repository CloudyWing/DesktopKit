using System.Windows;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 包住啟動階段：啟動委派擲出例外或逾時時，記錄、顯示固定訊息，並以結束碼結束應用程式。
/// </summary>
/// <remarks>
/// <see cref="StartupGuard" /> 只處理傳入的啟動委派內擲出的例外，涵蓋建立服務容器、啟動 Generic Host 與建立主視窗；
/// 啟動完成之後的執行期例外由 <see cref="GlobalExceptionHandler" /> 處理，兩者不共用狀態。
/// 記錄器在啟動前已可用時，先呼叫 <see cref="GlobalExceptionHandler.Attach" /> 再呼叫本類別；記錄器來自啟動委派內才建立的服務容器時，
/// 在委派內於容器建立之後立即呼叫 <see cref="GlobalExceptionHandler.Attach" />，容器建立之前的例外由本類別處理。
/// 顯示的訊息不含例外細節。
/// </remarks>
public static class StartupGuard {
    /// <summary>
    /// 同步執行啟動委派。
    /// </summary>
    /// <remarks>
    /// 同步委派無法被中斷，因此不套用逾時，<see cref="StartupGuardOptions.Timeout" /> 只對 <see cref="RunAsync" /> 有效。
    /// 回傳 <see langword="false" /> 時已顯示訊息並呼叫 <see cref="Application.Shutdown(int)" />，呼叫端必須立即返回。
    /// </remarks>
    /// <param name="application">要結束的應用程式。</param>
    /// <param name="startup">啟動委派。</param>
    /// <param name="options">選項，<see langword="null" /> 時使用預設值。</param>
    /// <param name="logger">記錄器，<see langword="null" /> 時不記錄。</param>
    /// <returns>啟動完成時為 <see langword="true" />；已顯示訊息並要求結束時為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="startup" /> 或 <paramref name="application" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的標題或訊息為空白。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options" /> 的 <see cref="StartupGuardOptions.Timeout" /> 不大於零，或超過約 49.7 天。</exception>
    public static bool Run(
        Application application,
        Action startup,
        StartupGuardOptions? options = null,
        ILogger? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(application);
        StartupGuardOptions effective = options ?? new StartupGuardOptions();
        effective.Validate();

        return CreateFlow(application, effective, logger).Run(startup);
    }

    /// <summary>
    /// 非同步執行啟動委派，必須在 UI 執行緒呼叫。
    /// </summary>
    /// <remarks>
    /// <see cref="StartupGuardOptions.Timeout" /> 非 <see langword="null" /> 時，傳給委派的 <see cref="CancellationToken" /> 會在逾時時取消，
    /// 委派不配合取消時也會在逾時返回，被放棄的委派仍在背景執行。回傳 <see langword="false" /> 時已顯示訊息並呼叫
    /// <see cref="Application.Shutdown(int)" />，呼叫端必須立即返回。
    /// </remarks>
    /// <param name="application">要結束的應用程式。</param>
    /// <param name="startup">啟動委派。</param>
    /// <param name="options">選項，<see langword="null" /> 時使用預設值。</param>
    /// <param name="logger">記錄器，<see langword="null" /> 時不記錄。</param>
    /// <returns>啟動完成時為 <see langword="true" />；已顯示訊息並要求結束時為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="startup" /> 或 <paramref name="application" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的標題或訊息為空白。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options" /> 的 <see cref="StartupGuardOptions.Timeout" /> 不大於零，或超過約 49.7 天。</exception>
    public static Task<bool> RunAsync(
        Application application,
        Func<CancellationToken, Task> startup,
        StartupGuardOptions? options = null,
        ILogger? logger = null
    ) {
        // 參數與選項在同步部分檢查，不經由回傳的 Task。
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(application);
        StartupGuardOptions effective = options ?? new StartupGuardOptions();
        effective.Validate();

        return CreateFlow(application, effective, logger).RunAsync(startup);
    }

    private static StartupFlow CreateFlow(Application application, StartupGuardOptions options, ILogger? logger) {
        return new StartupFlow(
            options,
            (title, message) => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error),
            application.Shutdown,
            TimeProvider.System,
            logger ?? NullLogger.Instance
        );
    }
}
