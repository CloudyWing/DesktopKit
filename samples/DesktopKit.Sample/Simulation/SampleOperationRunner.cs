using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Sample.Simulation;

/// <summary>
/// 模擬需要回報進度的耗時作業，作業以具名方式登記，讓忙碌指示與進度清單可以顯示並個別取消。
/// </summary>
public sealed class SampleOperationRunner {
    /// <summary>
    /// 匯出作業的名稱，同時作為忙碌指示顯示的文字。
    /// </summary>
    public const string ExportName = "匯出資料表結構（共 24 個資料表）";

    /// <summary>
    /// 同步作業的名稱，同時作為忙碌指示顯示的文字。
    /// </summary>
    public const string SyncName = "同步遠端設定與權限快取";

    private const int TableCount = 24;
    private static readonly TimeSpan TableDuration = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan SyncDuration = TimeSpan.FromSeconds(12);

    private readonly IOperationTracker tracker;
    private volatile bool isExportRunning;
    private volatile bool isSyncRunning;

    /// <summary>
    /// 初始化 <see cref="SampleOperationRunner" /> 類別的新執行個體。
    /// </summary>
    /// <param name="tracker">登記具名作業的追蹤器。</param>
    public SampleOperationRunner(IOperationTracker tracker) {
        ArgumentNullException.ThrowIfNull(tracker);

        this.tracker = tracker;
    }

    /// <summary>
    /// 在作業的執行狀態改變時發生。
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>
    /// 取得匯出作業是否執行中。
    /// </summary>
    public bool IsExportRunning => isExportRunning;

    /// <summary>
    /// 取得同步作業是否執行中。
    /// </summary>
    public bool IsSyncRunning => isSyncRunning;

    /// <summary>
    /// 啟動可回報百分比的匯出作業，逐一處理 24 個資料表；已在執行時不重複啟動。
    /// </summary>
    /// <returns>表示作業的工作。</returns>
    public async Task StartExportAsync() {
        if (isExportRunning) {
            return;
        }

        isExportRunning = true;
        Changed?.Invoke(this, EventArgs.Empty);
        try {
            await using ITrackedOperation operation = await tracker.BeginTrackedOperationAsync(ExportName);
            for (int table = 1; table <= TableCount; table++) {
                await Task.Delay(TableDuration, operation.CancellationToken);
                operation.ReportProgress(table * 100 / TableCount, $"已處理第 {table} 個資料表");
            }
        } catch (OperationCanceledException) {
            // 使用者按下取消，或協調器停止接受作業時，示範作業隨之結束。
        } finally {
            isExportRunning = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 啟動無法估算百分比的同步作業；已在執行時不重複啟動。
    /// </summary>
    /// <returns>表示作業的工作。</returns>
    public async Task StartSyncAsync() {
        if (isSyncRunning) {
            return;
        }

        isSyncRunning = true;
        Changed?.Invoke(this, EventArgs.Empty);
        try {
            await using ITrackedOperation operation = await tracker.BeginTrackedOperationAsync(SyncName);
            await Task.Delay(SyncDuration, operation.CancellationToken);
        } catch (OperationCanceledException) {
            // 使用者按下取消，或協調器停止接受作業時，示範作業隨之結束。
        } finally {
            isSyncRunning = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
