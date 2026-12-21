using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 指定鍵的作業進行期間，阻止系統因閒置逾時而進入睡眠。
/// </summary>
/// <remarks>
/// <para>
/// 作業鍵取自 <see cref="IOperationKeyMonitor" />（<c>AddDesktopKitBusyCoordinator</c> 註冊的忙碌協調器同時實作它）。
/// 沒有鍵的作業（<c>BeginOperationAsync</c> 的鍵為 <see langword="null" />）無法被指定，需要被保護的作業必須給鍵。
/// </para>
/// <para>
/// 只阻止「閒置逾時造成的系統睡眠」：不阻止使用者主動讓電腦睡眠（按電源鈕、闔上蓋子），也不阻止螢幕保護程式。
/// 預設只要求系統不睡眠，<see cref="SleepPreventionOptions.KeepDisplayOn" /> 為 <see langword="true" /> 時另外保持螢幕開啟。
/// Modern Standby 裝置以電池供電時，作業系統可能依電源原則提前結束睡眠需求，因此不保證作業期間一定不會睡眠。
/// </para>
/// <para>
/// 本類別不由 DI 自動建立（需要 App 指定鍵），App 必須在結束時呼叫 <see cref="Dispose" />；忘記釋放時，專用執行緒是背景執行緒，
/// 會隨處理序結束，由作業系統清除該執行緒的需求。
/// </para>
/// </remarks>
public sealed partial class SleepPreventionGuard : IDisposable {
    private readonly IOperationKeyMonitor monitor;
    private readonly string[] keys;
    private readonly ExecutionStateWorker worker;
    private readonly ILogger logger;
    private readonly Lock sync = new();
    private volatile bool isPreventingSleep;
    private bool isDisposed;

    /// <summary>
    /// 初始化 <see cref="SleepPreventionGuard" /> 類別的新執行個體。
    /// </summary>
    /// <param name="monitor">作業鍵觀察介面。</param>
    /// <param name="options">選項，建構時複製，之後的修改不影響本物件。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentNullException"><paramref name="monitor" /> 或 <paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><see cref="SleepPreventionOptions.Keys" /> 為空，或含 <see langword="null" /> 與空白。</exception>
    public SleepPreventionGuard(
        IOperationKeyMonitor monitor,
        SleepPreventionOptions options,
        ILogger<SleepPreventionGuard>? logger = null
    ) : this(monitor, options, new NativeExecutionStateApi(), logger) {
    }

    internal SleepPreventionGuard(
        IOperationKeyMonitor monitor,
        SleepPreventionOptions options,
        IExecutionStateApi api,
        ILogger<SleepPreventionGuard>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(api);

        IReadOnlyCollection<string>? optionKeys = options.Keys;
        if (optionKeys is null || optionKeys.Count == 0 || optionKeys.Any(key => string.IsNullOrWhiteSpace(key))) {
            throw new ArgumentException("必須指定至少一個作業鍵，且不可含 null 或空白。", nameof(options));
        }

        this.monitor = monitor;
        keys = [.. optionKeys];
        this.logger = logger ?? NullLogger<SleepPreventionGuard>.Instance;
        worker = new ExecutionStateWorker(api, options.KeepDisplayOn, this.logger);

        // 先訂閱再讀取初始狀態，已有進行中的作業也能涵蓋。
        monitor.KeyActivityChanged += OnKeyActivityChanged;
        Recompute();
    }

    /// <summary>
    /// 取得目前期望的狀態：至少一個指定鍵有作業進行中時為 <see langword="true" />。釋放之後恆為 <see langword="false" />。
    /// </summary>
    public bool IsPreventingSleep => isPreventingSleep;

    /// <summary>
    /// 取消事件訂閱，並在專用執行緒清除睡眠需求。可重複呼叫。
    /// </summary>
    public void Dispose() {
        lock (sync) {
            if (isDisposed) {
                return;
            }

            isDisposed = true;
            isPreventingSleep = false;
        }

        monitor.KeyActivityChanged -= OnKeyActivityChanged;
        worker.Dispose();
    }

    private void OnKeyActivityChanged(object? sender, OperationKeyActivityEventArgs e) {
        if (Array.IndexOf(keys, e.Key) < 0) {
            return;
        }

        Recompute();
    }

    // 事件的送達順序不保證，因此每次重新讀取全部指定鍵的目前狀態，不累加事件。
    // 計算與寫入期望值在同一把鎖內，避免兩個執行緒的計算結果以相反順序寫入；鎖序為守衛鎖再協調器鎖。
    private void Recompute() {
        lock (sync) {
            if (isDisposed) {
                return;
            }

            bool active;
            try {
                active = keys.Any(monitor.IsKeyActive);
            } catch (Exception exception) {
                LogReadFailed(exception);
                return;
            }

            isPreventingSleep = active;
            worker.SetDesired(active);
        }
    }

    [LoggerMessage(EventId = 4884, Level = LogLevel.Warning, Message = "讀取作業鍵狀態時擲出例外，維持前一個狀態。")]
    private partial void LogReadFailed(Exception exception);
}
