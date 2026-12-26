using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 持有一條專用的長壽背景執行緒，負責所有執行需求呼叫。系統睡眠需求是以呼叫的執行緒為單位，
/// 事件可能在任何（含執行緒集區）執行緒觸發，若在事件所在的執行緒呼叫，設定與清除可能落在不同執行緒而無法清除。
/// </summary>
/// <remarks>
/// 呼叫端只更新期望值並喚醒工作者；工作者喚醒後讀取最新的期望值，與已套用的值不同才呼叫，使多次快速變更合併為最後一個值。
/// 建構時沒有作業則工作者閒置等待，不呼叫任何 API。
/// </remarks>
internal sealed partial class ExecutionStateWorker : IDisposable {
    private static readonly TimeSpan JoinTimeout = TimeSpan.FromSeconds(2);

    private readonly IExecutionStateApi api;
    private readonly uint preventFlags;
    private readonly ILogger logger;
    private readonly SemaphoreSlim wake = new(0);
    private readonly Thread thread;
    private volatile bool desiredPrevent;
    private volatile bool stopRequested;
    private bool applied;
    private int disposeState;

    internal ExecutionStateWorker(IExecutionStateApi api, bool keepDisplayOn, ILogger logger) {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(logger);

        this.api = api;
        this.logger = logger;
        preventFlags = ExecutionStateFlags.Continuous
            | ExecutionStateFlags.SystemRequired
            | (keepDisplayOn ? ExecutionStateFlags.DisplayRequired : 0);

        thread = new Thread(Run) {
            IsBackground = true,
            Name = "DesktopKit.SleepPrevention"
        };
        thread.Start();
    }

    /// <summary>
    /// 更新期望值並喚醒工作者，不阻塞呼叫端。
    /// </summary>
    internal void SetDesired(bool prevent) {
        desiredPrevent = prevent;
        wake.Release();
    }

    public void Dispose() {
        if (Interlocked.Exchange(ref disposeState, 1) != 0) {
            return;
        }

        stopRequested = true;
        wake.Release();
        thread.Join(JoinTimeout);
    }

    private void Run() {
        while (true) {
            wake.Wait();
            if (stopRequested) {
                break;
            }

            ApplySafely(desiredPrevent);
        }

        // 結束前若已套用阻止狀態，在同一條執行緒清除。
        if (applied) {
            ApplySafely(false);
        }
    }

    // 專用執行緒上未處理的例外會終止整個處理序，且 DispatcherUnhandledException 攔不到。
    // 記錄器或 API 擲出的例外一律吞下並讓工作者繼續服務，使後續的變更與 Dispose 的清除仍能在同一條執行緒執行；
    // 失敗的套用不更新已套用值，下一次期望值變更時重試。
    private void ApplySafely(bool prevent) {
        try {
            Apply(prevent);
        } catch (Exception) {
            // 記錄器本身可能就是失敗來源，不再嘗試記錄。
        }
    }

    private void Apply(bool prevent) {
        if (prevent == applied) {
            return;
        }

        uint flags = prevent ? preventFlags : ExecutionStateFlags.Continuous;
        if (!api.TrySet(flags)) {
            // 已套用值不變，下一次期望值變更時重試。
            LogSetFailed();
            return;
        }

        applied = prevent;
        if (prevent) {
            LogPrevented();
        } else {
            LogReleased();
        }
    }

    [LoggerMessage(EventId = 4941, Level = LogLevel.Information, Message = "已要求系統不進入睡眠。")]
    private partial void LogPrevented();

    [LoggerMessage(EventId = 4942, Level = LogLevel.Information, Message = "已解除不進入睡眠的要求。")]
    private partial void LogReleased();

    [LoggerMessage(EventId = 4943, Level = LogLevel.Warning, Message = "設定系統睡眠需求失敗，下次狀態改變時重試。")]
    private partial void LogSetFailed();
}
