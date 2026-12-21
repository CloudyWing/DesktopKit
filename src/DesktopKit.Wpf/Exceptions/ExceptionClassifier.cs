using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 全域未處理例外的分類與處置邏輯，與真實的 <c>Dispatcher</c> 事件、提示視窗及結束程式分離，供單元測試驗證。
/// </summary>
/// <remarks>
/// 三個來源都可能在任意執行緒被呼叫，狀態只有「是否已開始結束」一個旗標，以 Interlocked 存取。
/// 記錄呼叫一律以 try/catch 包住，記錄器本身出錯不能使處理常式再擲出例外。
/// 錯誤提示不包含例外的任何細節。
/// </remarks>
internal sealed partial class ExceptionClassifier {
    private readonly ILogger logger;
    private readonly GlobalExceptionOptions options;
    private readonly Func<Exception, bool>? tryHandleGraphics;
    private readonly Action<string, string> showError;
    private readonly Action<int> exit;
    private int isExiting;

    internal ExceptionClassifier(
        ILogger logger,
        GlobalExceptionOptions options,
        Func<Exception, bool>? tryHandleGraphics,
        Action<string, string> showError,
        Action<int> exit
    ) {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(showError);
        ArgumentNullException.ThrowIfNull(exit);

        this.logger = logger;
        this.options = options;
        this.tryHandleGraphics = tryHandleGraphics;
        this.showError = showError;
        this.exit = exit;
    }

    /// <summary>
    /// 處理 UI 執行緒的未處理例外。
    /// </summary>
    /// <returns>應把事件標記為已處理時為 <see langword="true" />；交給 WPF 預設行為時為 <see langword="false" />。</returns>
    internal bool HandleDispatcherException(Exception exception) {
        ArgumentNullException.ThrowIfNull(exception);

        // 結束流程開始後，後續的 UI 例外只記錄並標記為已處理；自訂委派、圖形判定與 LeaveUnhandled 都略過，
        // 使「提示後結束」的流程不會被第二個例外中斷。
        if (Volatile.Read(ref isExiting) != 0) {
            Safe(() => LogUiException(exception));
            return true;
        }

        // 繪圖執行緒失效必須排在 WebView2 圖形例外判定之前：失效的例外可能擲出於 WebView 的圖形元件，
        // 該判定會吞下例外並重建 WebView，但合成分區已失效，重建無法恢復繪圖。
        if (TryHandleRenderFailure(exception)) {
            return true;
        }

        if (TryHandleGraphicsException(exception)) {
            return true;
        }

        UiExceptionAction action = ResolveAction(exception);
        Safe(() => LogUiException(exception));
        switch (action) {
            case UiExceptionAction.Ignore:
                return true;
            case UiExceptionAction.LeaveUnhandled:
                return false;
            default:
                ShowErrorAndExit();
                return true;
        }
    }

    /// <summary>
    /// 處理未被觀察的工作例外。例外一律標記為已觀察，內層例外逐一記錄。
    /// </summary>
    internal void HandleUnobservedTaskException(AggregateException exception, Action setObserved) {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(setObserved);

        setObserved();
        AggregateException flattened = exception.Flatten();
        if (flattened.InnerExceptions.Count == 0) {
            Safe(() => LogUnobservedTaskException(exception));
            return;
        }

        foreach (Exception inner in flattened.InnerExceptions) {
            Safe(() => LogUnobservedTaskException(inner));
        }
    }

    /// <summary>
    /// 處理 AppDomain 的未處理例外。執行階段即將終止，無法取消，只記錄。
    /// </summary>
    internal void HandleDomainException(object? exceptionObject, bool isTerminating) {
        if (exceptionObject is Exception exception) {
            Safe(() => LogDomainException(exception, isTerminating));
            return;
        }

        string description = $"{exceptionObject}";
        Safe(() => LogDomainNonException(description, isTerminating));
    }

    private bool TryHandleRenderFailure(Exception exception) {
        Action<Exception>? handler = options.RenderFailureHandler;
        if (handler is null || !RenderFailureExceptionDetector.IsRenderFailure(exception)) {
            return false;
        }

        Safe(() => LogRenderFailure(exception));
        try {
            handler(exception);
        } catch (Exception failure) {
            Safe(() => LogRenderFailureHandlerFailed(failure));
            return false;
        }

        return true;
    }

    private bool TryHandleGraphicsException(Exception exception) {
        if (tryHandleGraphics is null) {
            return false;
        }

        try {
            if (!tryHandleGraphics(exception)) {
                return false;
            }
        } catch (Exception failure) {
            Safe(() => LogGraphicsHandlerFailed(failure));
            return false;
        }

        Safe(LogGraphicsHandled);
        return true;
    }

    private UiExceptionAction ResolveAction(Exception exception) {
        if (options.UiExceptionHandler is null) {
            return UiExceptionAction.ShowErrorAndExit;
        }

        try {
            UiExceptionAction action = options.UiExceptionHandler(exception);
            return Enum.IsDefined(action) ? action : UiExceptionAction.ShowErrorAndExit;
        } catch (Exception failure) {
            Safe(() => LogUiHandlerFailed(failure));
            return UiExceptionAction.ShowErrorAndExit;
        }
    }

    private void ShowErrorAndExit() {
        // 結束流程已開始時，後續的例外只記錄，不再提示也不再結束。
        if (Interlocked.Exchange(ref isExiting, 1) != 0) {
            return;
        }

        try {
            showError(options.ErrorTitle ?? WpfTexts.GlobalErrorTitle, options.ErrorMessage ?? WpfTexts.GlobalErrorMessage);
        } catch (Exception failure) {
            // 提示顯示失敗時仍要結束程式。
            Safe(() => LogShowErrorFailed(failure));
        }

        exit(options.ExitCode);
    }

    private static void Safe(Action action) {
        try {
            action();
        } catch (Exception) {
            // 記錄器本身出錯不能使例外處理常式再擲出例外。
        }
    }

    [LoggerMessage(EventId = 4501, Level = LogLevel.Error, Message = "UI 執行緒發生未處理的例外。")]
    private partial void LogUiException(Exception exception);

    [LoggerMessage(EventId = 4502, Level = LogLevel.Error, Message = "UiExceptionHandler 擲出例外，改用預設處置（記錄、提示後結束）。")]
    private partial void LogUiHandlerFailed(Exception exception);

    [LoggerMessage(EventId = 4503, Level = LogLevel.Warning, Message = "顯示錯誤提示時擲出例外，仍會結束程式。")]
    private partial void LogShowErrorFailed(Exception exception);

    [LoggerMessage(EventId = 4504, Level = LogLevel.Warning, Message = "未被觀察的工作例外，已標記為已觀察。")]
    private partial void LogUnobservedTaskException(Exception exception);

    [LoggerMessage(EventId = 4505, Level = LogLevel.Critical, Message = "AppDomain 發生未處理的例外，IsTerminating={IsTerminating}。")]
    private partial void LogDomainException(Exception exception, bool isTerminating);

    [LoggerMessage(EventId = 4506, Level = LogLevel.Critical, Message = "AppDomain 發生未處理的例外（非 Exception 物件）：{Description}，IsTerminating={IsTerminating}。")]
    private partial void LogDomainNonException(string description, bool isTerminating);

    [LoggerMessage(EventId = 4507, Level = LogLevel.Warning, Message = "判定 WebView2 圖形例外時擲出例外，改走一般處置。")]
    private partial void LogGraphicsHandlerFailed(Exception exception);

    [LoggerMessage(EventId = 4508, Level = LogLevel.Warning, Message = "已知的 WebView2 圖形例外已交由 WebView 重建處理。")]
    private partial void LogGraphicsHandled();

    [LoggerMessage(EventId = 4509, Level = LogLevel.Warning, Message = "UI 例外判定為繪圖執行緒失效，已交給 RenderFailureHandler。")]
    private partial void LogRenderFailure(Exception exception);

    [LoggerMessage(EventId = 4510, Level = LogLevel.Warning, Message = "RenderFailureHandler 擲出例外，改走一般處置。")]
    private partial void LogRenderFailureHandlerFailed(Exception exception);
}
