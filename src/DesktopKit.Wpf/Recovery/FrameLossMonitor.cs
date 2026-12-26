using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 偵測最新的影格是否沒有呈現出來，需要時要求補畫，並限制重試次數。
/// </summary>
/// <remarks>
/// <para>
/// 最後一次成功呈現之後還有影格到達，代表最新內容遺失。沒有新的成功影格、視窗狀態沒有改變時，
/// 監看器沒有計時器也沒有輪詢。
/// </para>
/// <para>
/// 狀態只在 UI 執行緒讀寫。計時器回呼只負責派送。<see cref="IFrameSource.ContentChanged" /> 在控制項的影格處理常式內引發，
/// 因此處理常式只記錄狀態與排程，且不讓例外傳出。
/// </para>
/// </remarks>
internal sealed partial class FrameLossMonitor : IDisposable {
    private const int MaxRetries = 8;
    private const int MaxConsecutiveExhaustions = 3;

    private static readonly TimeSpan settleDelay = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan confirmDelay = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan[] retryDelays = [
        TimeSpan.FromMilliseconds(100),
        TimeSpan.FromMilliseconds(200),
        TimeSpan.FromMilliseconds(400),
        TimeSpan.FromMilliseconds(800),
        TimeSpan.FromMilliseconds(1600)
    ];

    private readonly IFrameSource source;
    private readonly TimeProvider timeProvider;
    private readonly Action<Action> post;
    private readonly ILogger logger;
    private readonly ITimer timer;
    private long acceptedCount = -1;
    private long? acceptedTimestamp;
    private int retries;
    private int exhaustions;
    private bool hasRedrawn;
    private bool isConfirming;
    private bool isScheduled;
    private bool isExhaustionLogged;
    private bool isStopped;

    /// <summary>
    /// 初始化 <see cref="FrameLossMonitor" /> 類別的新執行個體，並排定第一次檢查。
    /// </summary>
    /// <param name="source">影格狀態的來源，由監看器負責釋放。</param>
    /// <param name="timeProvider">計時使用的時間來源。</param>
    /// <param name="post">把工作排到 UI 執行緒的委派。</param>
    /// <param name="logger">記錄器。</param>
    internal FrameLossMonitor(IFrameSource source, TimeProvider timeProvider, Action<Action> post, ILogger logger) {
        this.source = source;
        this.timeProvider = timeProvider;
        this.post = post;
        this.logger = logger;
        timer = timeProvider.CreateTimer(OnTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        source.ContentChanged += OnContentChanged;
        Schedule(settleDelay);
    }

    /// <summary>
    /// 視窗恢復可見、離開最小化或取得焦點時呼叫，沒有排定中的檢查時排定一次。
    /// </summary>
    internal void Recheck() {
        if (isStopped) {
            return;
        }

        try {
            Wake();
        } catch (Exception exception) {
            Fail(exception);
        }
    }

    /// <inheritdoc />
    public void Dispose() {
        Stop();
    }

    private void OnContentChanged(bool isAccepted) {
        if (isStopped) {
            return;
        }

        try {
            if (isAccepted) {
                acceptedCount = source.ArrivedCount;
                acceptedTimestamp = timeProvider.GetTimestamp();
            } else {
                acceptedCount = -1;
            }

            // 已有排定的檢查時不重設計時器，持續有動畫的頁面不會每個影格都改排。
            Wake();
        } catch (Exception exception) {
            Fail(exception);
        }
    }

    private void Wake() {
        if (isScheduled) {
            return;
        }

        retries = 0;
        isConfirming = false;
        Schedule(settleDelay);
    }

    private void Schedule(TimeSpan delay) {
        isScheduled = true;
        timer.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void OnTimer(object? state) {
        try {
            post(Check);
        } catch (Exception exception) {
            // 計時器回呼在執行緒集區，例外傳出會結束處理序。
            LogFrameMonitorFailed(exception);
        }
    }

    private void Check() {
        if (isStopped) {
            return;
        }

        isScheduled = false;
        try {
            Evaluate();
        } catch (Exception exception) {
            Fail(exception);
        }
    }

    private void Evaluate() {
        if (!source.IsPresentable) {
            isConfirming = false;
            LogFrameCheck("目前無法呈現", retries);
            return;
        }

        if (acceptedTimestamp is long timestamp) {
            TimeSpan elapsed = timeProvider.GetElapsedTime(timestamp);
            if (elapsed < settleDelay) {
                isConfirming = false;
                LogFrameCheck("畫面仍在更新", retries);
                Schedule(settleDelay - elapsed);
                return;
            }
        }

        // 鎖定不可用時補畫出來的影格同樣會被丟棄。
        bool isLockAvailable = source.TryProbeLock();
        if (isLockAvailable && source.ArrivedCount == acceptedCount) {
            retries = 0;
            exhaustions = 0;
            hasRedrawn = false;
            LogFrameCheck("沒有遺失", retries);
            if (isConfirming) {
                isConfirming = false;
            } else {
                isConfirming = true;
                Schedule(confirmDelay);
            }

            return;
        }

        isConfirming = false;
        LogFrameCheck(isLockAvailable ? "有遺失" : "無法鎖定", retries);
        if (retries == MaxRetries) {
            Exhaust();
            return;
        }

        if (isLockAvailable) {
            hasRedrawn = true;
            LogFrameRedraw(acceptedCount, source.ArrivedCount);
            source.RequestRedraw();
        }

        TimeSpan delay = retryDelays[Math.Min(retries, retryDelays.Length - 1)];
        retries++;
        Schedule(delay);
    }

    private void Exhaust() {
        if (!isExhaustionLogged) {
            isExhaustionLogged = true;
            LogFrameRetriesExhausted(MaxRetries);
        }

        // 只因鎖定不可用而耗盡時（例如螢幕鎖定）不累計，避免停用。
        if (!hasRedrawn) {
            return;
        }

        hasRedrawn = false;
        exhaustions++;
        if (exhaustions >= MaxConsecutiveExhaustions) {
            LogFrameMonitorDisabled(exhaustions);
            Stop();
        }
    }

    private void Fail(Exception exception) {
        LogFrameMonitorFailed(exception);
        Stop();
    }

    private void Stop() {
        if (isStopped) {
            return;
        }

        isStopped = true;
        timer.Dispose();
        try {
            source.ContentChanged -= OnContentChanged;
            source.Dispose();
        } catch (Exception exception) {
            // 舊控制項可能已經釋放，取消訂閱失敗只記錄。
            LogFrameSourceReleaseFailed(exception);
        }
    }

    [LoggerMessage(EventId = 4920, Level = LogLevel.Trace, Message = "畫面檢查：{Outcome}，已重試 {Retries} 次。")]
    private partial void LogFrameCheck(string outcome, int retries);

    [LoggerMessage(EventId = 4921, Level = LogLevel.Debug, Message = "最新的影格沒有呈現，要求補畫。已呈現到第 {AcceptedCount} 格，已收到 {ArrivedCount} 格。")]
    private partial void LogFrameRedraw(long acceptedCount, long arrivedCount);

    [LoggerMessage(EventId = 4922, Level = LogLevel.Warning, Message = "重試 {Retries} 次後仍無法確認畫面為最新內容，暫停檢查直到下一次畫面或視窗狀態改變。")]
    private partial void LogFrameRetriesExhausted(int retries);

    [LoggerMessage(EventId = 4923, Level = LogLevel.Warning, Message = "連續 {Count} 輪補畫都沒有成功，停用這個 WebView 的自動補畫。")]
    private partial void LogFrameMonitorDisabled(int count);

    [LoggerMessage(EventId = 4924, Level = LogLevel.Warning, Message = "畫面檢查擲出例外，停用這個 WebView 的自動補畫。")]
    private partial void LogFrameMonitorFailed(Exception exception);

    [LoggerMessage(EventId = 4925, Level = LogLevel.Debug, Message = "釋放畫面檢查的影格來源失敗。")]
    private partial void LogFrameSourceReleaseFailed(Exception exception);
}
