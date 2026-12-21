using System.Diagnostics;
using System.Windows.Threading;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 在專屬背景執行緒定期探測 UI 執行緒，連續未回應達門檻時通知一次後結束。
/// </summary>
/// <remarks>
/// <para>
/// 探測以 <see cref="DispatcherPriority.Send" /> 投遞，UI 執行緒只要仍在處理訊息就會立即執行，不受低優先權工作影響。
/// 以繪圖執行緒失效為例，UI 執行緒卡在等待繪圖執行緒的鎖，探測不會被處理。
/// </para>
/// <para>
/// 偵錯工具附加期間與系統睡眠恢復的那一輪不計入未回應次數，避免中斷點與睡眠造成誤判。
/// </para>
/// </remarks>
internal sealed class UiThreadWatchdog : IDisposable {
    internal const int ProbeIntervalSeconds = 5;

    private static readonly TimeSpan JoinTimeout = TimeSpan.FromSeconds(1);

    private readonly Func<ProbeResult> probe;
    private readonly Action onUnresponsive;
    private readonly Func<bool> isDebuggerAttached;
    private readonly Func<long> getTickCount64;
    private readonly Func<TimeSpan, bool> waitForStop;
    private readonly ILogger logger;
    private readonly ManualResetEventSlim stopSignal = new(false);
    private readonly TimeSpan interval;
    private readonly int missThreshold;
    private readonly long resumeThresholdMilliseconds;
    private Thread? thread;
    private int disposed;

    /// <summary>
    /// 初始化看門狗。
    /// </summary>
    /// <param name="probe">探測 UI 執行緒的委派，每個週期呼叫一次。</param>
    /// <param name="onUnresponsive">達到未回應門檻時呼叫一次的委派，在看門狗執行緒執行。</param>
    /// <param name="unresponsiveTimeout">UI 執行緒未回應的容忍時間，必須大於零。</param>
    /// <param name="logger">記錄器。</param>
    /// <param name="isDebuggerAttached">取得是否有偵錯工具附加，預設為 <see cref="Debugger.IsAttached" />。</param>
    /// <param name="getTickCount64">取得系統執行毫秒數，預設為 <see cref="Environment.TickCount64" />。</param>
    /// <param name="waitForStop">等待指定時間，收到停止訊號時回傳 <see langword="true" />；預設等待內部的停止訊號。</param>
    /// <exception cref="ArgumentNullException">必要的參數為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="unresponsiveTimeout" /> 不大於零。</exception>
    internal UiThreadWatchdog(
        Func<ProbeResult> probe,
        Action onUnresponsive,
        TimeSpan unresponsiveTimeout,
        ILogger logger,
        Func<bool>? isDebuggerAttached = null,
        Func<long>? getTickCount64 = null,
        Func<TimeSpan, bool>? waitForStop = null
    ) {
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(onUnresponsive);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(unresponsiveTimeout, TimeSpan.Zero);

        this.probe = probe;
        this.onUnresponsive = onUnresponsive;
        this.logger = logger;
        this.isDebuggerAttached = isDebuggerAttached ?? (() => Debugger.IsAttached);
        this.getTickCount64 = getTickCount64 ?? (() => Environment.TickCount64);
        this.waitForStop = waitForStop ?? (duration => stopSignal.Wait(duration));

        interval = TimeSpan.FromTicks(Math.Min(TimeSpan.FromSeconds(ProbeIntervalSeconds).Ticks, unresponsiveTimeout.Ticks));
        missThreshold = Math.Max(1, (int)Math.Ceiling(unresponsiveTimeout.TotalSeconds / interval.TotalSeconds));
        // 兩個週期的毫秒數向上取整且至少 1，避免週期小於 0.5 毫秒時門檻截斷為 0 而每輪都被判定為睡眠恢復。
        resumeThresholdMilliseconds = Math.Max(1, (long)Math.Ceiling(2 * interval.TotalMilliseconds));
    }

    /// <summary>
    /// 建立以 <see cref="DispatcherPriority.Send" /> 探測指定 Dispatcher 的委派。
    /// </summary>
    /// <remarks>
    /// 每個週期最多只有一個探測在佇列中：上一個尚未被處理時不再投遞，回報 <see cref="ProbeResult.Unresponsive" />。
    /// 第一次呼叫只投遞探測並回報 <see cref="ProbeResult.Responded" />。
    /// </remarks>
    /// <param name="dispatcher">要探測的 Dispatcher。</param>
    /// <returns>每個週期呼叫一次的探測委派。</returns>
    internal static Func<ProbeResult> CreateDispatcherProbe(Dispatcher dispatcher) {
        ArgumentNullException.ThrowIfNull(dispatcher);

        int pending = 0;
        return () => {
            if (dispatcher.HasShutdownStarted) {
                return ProbeResult.Stopped;
            }

            if (Volatile.Read(ref pending) != 0) {
                return ProbeResult.Unresponsive;
            }

            Volatile.Write(ref pending, 1);
            _ = dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => Volatile.Write(ref pending, 0)));
            return ProbeResult.Responded;
        };
    }

    /// <summary>
    /// 在專屬背景執行緒開始探測。
    /// </summary>
    internal void Start() {
        if (Volatile.Read(ref disposed) != 0 || thread is not null) {
            return;
        }

        thread = new Thread(RunGuarded) {
            IsBackground = true,
            Name = "DesktopKit.UiThreadWatchdog"
        };
        thread.Start();
    }

    /// <summary>
    /// 在目前執行緒執行探測迴圈，直到通知未回應、UI 執行緒開始關閉或收到停止訊號。
    /// </summary>
    internal void Run() {
        int misses = 0;
        long? lastTick = null;

        while (true) {
            long tick = getTickCount64();
            bool resumed = lastTick is long previous && tick - previous > resumeThresholdMilliseconds;
            lastTick = tick;

            if (isDebuggerAttached()) {
                misses = 0;
            } else {
                ProbeResult result = probe();
                if (result == ProbeResult.Stopped) {
                    return;
                }

                if (resumed) {
                    // 兩輪之間隔了遠超過一個週期，推定系統睡眠後恢復，這一輪的結果不可靠。
                    misses = 0;
                } else if (result == ProbeResult.Responded) {
                    misses = 0;
                } else if (++misses >= missThreshold) {
                    onUnresponsive();
                    return;
                }
            }

            if (waitForStop(interval)) {
                return;
            }
        }
    }

    /// <summary>
    /// 停止探測並等待執行緒結束，最多等待一秒。
    /// </summary>
    public void Dispose() {
        if (Interlocked.Exchange(ref disposed, 1) != 0) {
            return;
        }

        stopSignal.Set();
        Thread? current = thread;
        if (current is not null && current != Thread.CurrentThread) {
            current.Join(JoinTimeout);
        }
    }

    private void RunGuarded() {
        try {
            Run();
        } catch (Exception exception) {
            // 看門狗自身失敗時只停止監看，不影響應用程式。
            RenderFailureLog.WatchdogFailed(logger, exception);
        }
    }

    /// <summary>
    /// 探測結果。
    /// </summary>
    internal enum ProbeResult {
        /// <summary>
        /// UI 執行緒已處理上一次的探測。
        /// </summary>
        Responded,

        /// <summary>
        /// 上一次的探測仍未被處理。
        /// </summary>
        Unresponsive,

        /// <summary>
        /// UI 執行緒已開始關閉，不需要再探測。
        /// </summary>
        Stopped
    }
}
