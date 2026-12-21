using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 繪圖執行緒失效換手的記錄事件定義，EventId 為 4901 至 4912。
/// </summary>
internal static partial class RenderFailureLog {
    [LoggerMessage(EventId = 4901, Level = LogLevel.Warning, Message = "偵測到繪圖執行緒失效，開始換手，來源 {Trigger}。")]
    internal static partial void RestartStarted(ILogger logger, RenderFailureTrigger trigger);

    [LoggerMessage(EventId = 4902, Level = LogLevel.Warning, Message = "等待進行中的作業結束逾時（{Timeout}），仍繼續換手。")]
    internal static partial void ActiveOperationsTimedOut(ILogger logger, TimeSpan timeout);

    [LoggerMessage(EventId = 4903, Level = LogLevel.Information, Message = "關閉流程已開始，不啟動新程序，等待關閉流程結束程序。")]
    internal static partial void ShutdownInProgress(ILogger logger);

    [LoggerMessage(EventId = 4904, Level = LogLevel.Warning, Message = "已要求結束或關閉流程進行中，不啟動新程序，只結束目前程序。")]
    internal static partial void ExitRequested(ILogger logger);

    [LoggerMessage(EventId = 4905, Level = LogLevel.Warning, Message = "{Window} 內已換手 {Count} 次，達到上限，不啟動新程序，只結束目前程序。")]
    internal static partial void RestartLimitReached(ILogger logger, int count, TimeSpan window);

    [LoggerMessage(EventId = 4906, Level = LogLevel.Warning, Message = "讀取換手紀錄失敗，視為沒有紀錄。")]
    internal static partial void ReadRestartHistoryFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4907, Level = LogLevel.Warning, Message = "寫入換手紀錄失敗，仍繼續換手。")]
    internal static partial void WriteRestartHistoryFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4908, Level = LogLevel.Warning, Message = "已啟動新程序 {NewProcessId}。")]
    internal static partial void NewProcessStarted(ILogger logger, int newProcessId);

    [LoggerMessage(EventId = 4909, Level = LogLevel.Error, Message = "新程序啟動失敗，仍結束目前程序。")]
    internal static partial void NewProcessFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4910, Level = LogLevel.Information, Message = "由前一個程序重新啟動，來源 {Trigger}，等待前一個程序的結果 {Result}。")]
    internal static partial void PreviousProcessWaited(ILogger logger, RenderFailureTrigger? trigger, PreviousProcessWaitResult result);

    [LoggerMessage(EventId = 4911, Level = LogLevel.Warning, Message = "等待前一個程序結束逾時（{Timeout}），繼續啟動。")]
    internal static partial void PreviousProcessWaitTimedOut(ILogger logger, TimeSpan timeout);

    [LoggerMessage(EventId = 4912, Level = LogLevel.Error, Message = "UI 執行緒監看器失敗，已停止監看。")]
    internal static partial void WatchdogFailed(ILogger logger, Exception exception);
}
