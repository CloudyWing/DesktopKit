using System.Windows;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 攔截 Dispatcher、AppDomain 與未被觀察的工作例外，交給 <see cref="ILogger" /> 記錄並依選項處置。
/// </summary>
/// <remarks>
/// UI 執行緒例外的處置順序為：結束流程已開始時只記錄；設有 <see cref="GlobalExceptionOptions.RenderFailureHandler" /> 且例外為 WPF 繪圖執行緒失效時，
/// 交給該委派；已知的 WebView2 圖形例外交給 <see cref="BlazorWebViewHost.TryHandleUnhandledException(Exception)" /> 判定並以重建處理；
/// 其餘 UI 執行緒例外預設記錄、顯示不含細節的錯誤提示後結束程式，可由 <see cref="GlobalExceptionOptions.UiExceptionHandler" /> 覆寫。
/// 未被觀察的工作例外一律標記為已觀察；AppDomain 的例外無法取消，只記錄。
/// 例外的訊息文字隨例外物件交給記錄器，是否過濾由 App 的 logging provider 決定。
/// </remarks>
public sealed class GlobalExceptionHandler : IDisposable {
    private readonly Application application;
    private readonly ExceptionClassifier classifier;
    private readonly HostReference hostReference;
    private int isDisposed;

    private GlobalExceptionHandler(Application application, ExceptionClassifier classifier, HostReference hostReference) {
        this.application = application;
        this.classifier = classifier;
        this.hostReference = hostReference;
        application.DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    /// <summary>
    /// 開始攔截未處理的例外。同一個 <see cref="Application" /> 重複呼叫不會被禁止，各自呼叫 <see cref="Dispose" /> 只取消自己的訂閱。
    /// </summary>
    /// <param name="application">要攔截的應用程式。</param>
    /// <param name="logger">記錄器。</param>
    /// <param name="options">選項；為 <see langword="null" /> 時使用預設值。</param>
    /// <param name="host">BlazorWebView 宿主。提供時，已知的 WebView2 圖形例外交給它判定並重建；為 <see langword="null" /> 時不判定。</param>
    /// <returns>可用於取消訂閱的控制代碼。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="application" /> 或 <paramref name="logger" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的提示標題或內文為空白。</exception>
    public static GlobalExceptionHandler Attach(
        Application application,
        ILogger logger,
        GlobalExceptionOptions? options = null,
        BlazorWebViewHost? host = null
    ) {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(logger);

        GlobalExceptionOptions effective = options ?? new GlobalExceptionOptions();
        if (effective.ErrorTitle is not null) {
            ArgumentException.ThrowIfNullOrWhiteSpace(effective.ErrorTitle, nameof(options));
        }

        if (effective.ErrorMessage is not null) {
            ArgumentException.ThrowIfNullOrWhiteSpace(effective.ErrorMessage, nameof(options));
        }

        HostReference hostReference = new() { Value = host };
        ExceptionClassifier classifier = new(
            logger,
            effective,
            exception => hostReference.Value?.TryHandleUnhandledException(exception) ?? false,
            ShowError,
            application.Shutdown
        );
        return new GlobalExceptionHandler(application, classifier, hostReference);
    }

    /// <summary>
    /// 設定用於判定已知 WebView2 圖形例外的宿主。宿主通常在主視窗內建立，因此可以先在啟動早期呼叫
    /// <see cref="Attach(Application, ILogger, GlobalExceptionOptions?, BlazorWebViewHost?)" /> 攔截啟動期的例外，宿主建立之後再呼叫本方法。
    /// 沒有設定宿主時，圖形例外與其他 UI 執行緒例外一樣走一般處置。
    /// </summary>
    /// <param name="host">BlazorWebView 宿主。</param>
    /// <exception cref="ArgumentNullException"><paramref name="host" /> 為 <see langword="null" />。</exception>
    public void SetHost(BlazorWebViewHost host) {
        ArgumentNullException.ThrowIfNull(host);

        hostReference.Value = host;
    }

    /// <summary>
    /// 取消三個事件的訂閱。
    /// </summary>
    public void Dispose() {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0) {
            return;
        }

        application.DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }

    private static void ShowError(string title, string message) {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e) {
        if (e.Exception is null) {
            return;
        }

        if (classifier.HandleDispatcherException(e.Exception)) {
            e.Handled = true;
        }
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e) {
        classifier.HandleDomainException(e.ExceptionObject, e.IsTerminating);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e) {
        classifier.HandleUnobservedTaskException(e.Exception, e.SetObserved);
    }

    private sealed class HostReference {
        private volatile BlazorWebViewHost? value;

        internal BlazorWebViewHost? Value {
            get => value;
            set => this.value = value;
        }
    }
}
