using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 釋放被替換下來的舊控制項：先等待正常釋放，逾時或失敗時強制釋放，最後一律移除。釋放過程的失敗只記錄，不擲出。
/// </summary>
/// <remarks>
/// BlazorWebView 的正常釋放可能永遠不會完成，導致舊的 WebView2 程序殘留，因此以逾時保護，
/// 逾時後改由呼叫端提供的強制釋放動作直接釋放底層控制項。
/// </remarks>
internal sealed partial class WebViewReleaser {
    private readonly TimeSpan releaseTimeout;
    private readonly TimeProvider timeProvider;
    private readonly ILogger logger;

    internal WebViewReleaser(TimeSpan releaseTimeout, TimeProvider timeProvider, ILogger logger) {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        this.releaseTimeout = releaseTimeout;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    /// <summary>
    /// 釋放舊控制項。正常釋放在逾時內成功時不強制釋放；逾時或失敗時呼叫強制釋放；不論結果如何，最後都會呼叫移除。
    /// </summary>
    /// <param name="disposeAsync">正常釋放舊控制項。</param>
    /// <param name="forceDispose">強制釋放底層控制項，找不到可釋放的控制項時回傳 <see langword="false" />。</param>
    /// <param name="remove">自視覺樹移除舊控制項。</param>
    internal async Task ReleaseAsync(Func<ValueTask> disposeAsync, Func<bool> forceDispose, Action remove) {
        ArgumentNullException.ThrowIfNull(disposeAsync);
        ArgumentNullException.ThrowIfNull(forceDispose);
        ArgumentNullException.ThrowIfNull(remove);

        // 此類別在 UI 執行緒執行，移除舊控制項需要回到 UI 執行緒，因此 await 不加 ConfigureAwait(false)。
        try {
            bool isDisposed = await TryDisposeAsync(disposeAsync);
            if (!isDisposed) {
                TryForceDispose(forceDispose);
            }
        } finally {
            remove();
        }
    }

    private async Task<bool> TryDisposeAsync(Func<ValueTask> disposeAsync) {
        Task? disposeTask = null;
        try {
            disposeTask = disposeAsync().AsTask();
            await disposeTask.WaitAsync(releaseTimeout, timeProvider);
            LogReleased();
            return true;
        } catch (TimeoutException) when (disposeTask is not null && !disposeTask.IsCompleted) {
            LogReleaseTimedOut(releaseTimeout.TotalSeconds);
            ObserveFaultAfterTimeout(disposeTask);
            return false;
        } catch (Exception exception) {
            // 舊控制項的圖形資源可能已失效，釋放失敗只記錄，後續改走強制釋放。
            LogReleaseFailed(exception);
            return false;
        }
    }

    // 放棄等待的釋放工作之後若才失敗，需要觀察例外並記錄，避免出現未觀察的工作例外。
    private void ObserveFaultAfterTimeout(Task disposeTask) {
        _ = disposeTask.ContinueWith(
            completed => LogReleaseFaultedAfterTimeout(completed.Exception!.GetBaseException()),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
    }

    private void TryForceDispose(Func<bool> forceDispose) {
        try {
            if (forceDispose()) {
                LogForceDisposed();
            } else {
                LogForceDisposeControlNotFound();
            }
        } catch (Exception exception) {
            // 強制釋放不重試，失敗只記錄。
            LogForceDisposeFailed(exception);
        }
    }

    [LoggerMessage(EventId = 4131, Level = LogLevel.Information, Message = "舊控制項已正常釋放。")]
    private partial void LogReleased();

    [LoggerMessage(EventId = 4132, Level = LogLevel.Warning, Message = "舊控制項在 {Seconds} 秒內沒有釋放完成，改為強制釋放。")]
    private partial void LogReleaseTimedOut(double seconds);

    [LoggerMessage(EventId = 4133, Level = LogLevel.Warning, Message = "舊控制項釋放失敗，改為強制釋放。")]
    private partial void LogReleaseFailed(Exception exception);

    [LoggerMessage(EventId = 4134, Level = LogLevel.Information, Message = "舊控制項已強制釋放。")]
    private partial void LogForceDisposed();

    [LoggerMessage(EventId = 4135, Level = LogLevel.Warning, Message = "強制釋放失敗，找不到底層的 WebView2 控制項。")]
    private partial void LogForceDisposeControlNotFound();

    [LoggerMessage(EventId = 4136, Level = LogLevel.Warning, Message = "強制釋放舊控制項時擲出例外。")]
    private partial void LogForceDisposeFailed(Exception exception);

    [LoggerMessage(EventId = 4137, Level = LogLevel.Warning, Message = "舊控制項在逾時之後才釋放失敗。")]
    private partial void LogReleaseFaultedAfterTimeout(Exception exception);
}
