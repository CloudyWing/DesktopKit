using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 啟動失敗處理的流程：記錄、顯示固定訊息、結束，與 WPF 的視窗和應用程式物件分離，供單元測試驗證。
/// </summary>
internal sealed partial class StartupFlow {
    private readonly StartupGuardOptions options;
    private readonly Action<string, string> showMessage;
    private readonly Action<int> exit;
    private readonly TimeProvider timeProvider;
    private readonly ILogger logger;

    /// <param name="options">已驗證的選項。</param>
    /// <param name="showMessage">顯示訊息的委派，參數依序為標題與內文。</param>
    /// <param name="exit">結束應用程式的委派，參數為結束碼。</param>
    /// <param name="timeProvider">計算逾時用的時間來源。</param>
    /// <param name="logger">記錄器。</param>
    internal StartupFlow(
        StartupGuardOptions options,
        Action<string, string> showMessage,
        Action<int> exit,
        TimeProvider timeProvider,
        ILogger logger
    ) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(showMessage);
        ArgumentNullException.ThrowIfNull(exit);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        this.options = options;
        this.showMessage = showMessage;
        this.exit = exit;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    /// <summary>
    /// 同步執行啟動委派。同步委派無法被中斷，因此不套用逾時。
    /// </summary>
    /// <returns>啟動完成時為 <see langword="true" />；已顯示訊息並要求結束時為 <see langword="false" />。</returns>
    internal bool Run(Action startup) {
        ArgumentNullException.ThrowIfNull(startup);

        try {
            startup();
            return true;
        } catch (Exception exception) {
            LogStartupFailed(exception);
            Fail(options.FailureMessage);
            return false;
        }
    }

    /// <summary>
    /// 非同步執行啟動委派，設定逾時時另外保證委派不配合取消也能返回。
    /// </summary>
    /// <returns>啟動完成時為 <see langword="true" />；已顯示訊息並要求結束時為 <see langword="false" />。</returns>
    internal async Task<bool> RunAsync(Func<CancellationToken, Task> startup) {
        ArgumentNullException.ThrowIfNull(startup);

        // 續行需要回到 UI 執行緒呼叫結束與顯示訊息，因此 await 不加 ConfigureAwait(false)。
        TimeSpan? timeout = options.Timeout;
        using CancellationTokenSource? timeoutSource = timeout.HasValue
            ? new CancellationTokenSource(timeout.Value, timeProvider)
            : null;
        Task? startupTask = null;
        try {
            startupTask = startup(timeoutSource?.Token ?? CancellationToken.None);

            // 等待與委派共用同一個計時器，使啟動委派的同步段耗時也算在時間上限之內，不另外再等一個完整的 Timeout。
            // 委派不配合取消時，WaitAsync 仍會在逾時後返回。
            if (timeoutSource is not null) {
                await startupTask.WaitAsync(timeoutSource.Token);
            } else {
                await startupTask;
            }

            return true;
        } catch (OperationCanceledException) when (timeoutSource is { IsCancellationRequested: true }) {
            // 委派沒有配合取消時，被放棄的委派仍在背景執行，之後的例外需要被觀察。
            if (startupTask is not null) {
                ObserveFault(startupTask);
            }

            LogStartupTimedOut(timeout ?? TimeSpan.Zero);
            Fail(options.TimedOutMessage);
            return false;
        } catch (Exception exception) {
            // 包含啟動委派自行取消（逾時來源未取消）與自行擲出 TimeoutException 的情況，一律視為啟動失敗。
            LogStartupFailed(exception);
            Fail(options.FailureMessage);
            return false;
        }
    }

    // 順序固定為顯示訊息、結束；顯示訊息失敗仍要結束。
    private void Fail(string message) {
        try {
            showMessage(options.FailureTitle, message);
        } catch (Exception exception) {
            LogShowMessageFailed(exception);
        }

        exit(options.ExitCode);
    }

    private static void ObserveFault(Task task) {
        _ = task.ContinueWith(
            static completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
    }

    [LoggerMessage(EventId = 4601, Level = LogLevel.Error, Message = "應用程式啟動失敗。")]
    private partial void LogStartupFailed(Exception exception);

    [LoggerMessage(EventId = 4602, Level = LogLevel.Error, Message = "應用程式啟動逾時，時間上限 {Timeout}。")]
    private partial void LogStartupTimedOut(TimeSpan timeout);

    [LoggerMessage(EventId = 4603, Level = LogLevel.Warning, Message = "顯示啟動失敗訊息時擲出例外，仍會結束應用程式。")]
    private partial void LogShowMessageFailed(Exception exception);
}
