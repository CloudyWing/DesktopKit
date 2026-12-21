namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 繪圖執行緒失效後換新程序的選項：卡死門檻、重啟次數上限與各項等待時間。
/// </summary>
/// <remarks>
/// 所有 <see cref="TimeSpan" /> 必須大於零且不超過 <c>TimeSpan.FromMilliseconds(int.MaxValue)</c>，<see cref="MaxRestarts" /> 必須至少為 1，
/// 不符時啟動流程擲出 <see cref="ArgumentOutOfRangeException" />。
/// </remarks>
public sealed class RenderFailureRecoveryOptions {
    private static readonly TimeSpan MaxTimeSpan = TimeSpan.FromMilliseconds(int.MaxValue);

    /// <summary>
    /// 取得或設定 UI 執行緒連續沒有回應多久（不含系統睡眠與偵錯工具附加的時間）後，判定為繪圖執行緒失效。
    /// </summary>
    /// <value>預設為 60 秒。</value>
    public TimeSpan UnresponsiveTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// 取得或設定換手前等待進行中作業結束的上限；逾時後仍會繼續換手。
    /// </summary>
    /// <value>預設為 2 分鐘。</value>
    public TimeSpan ActiveOperationsTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// 取得或設定 <see cref="RestartWindow" /> 內最多換手的次數；已達上限時只結束目前程序，不再啟動新程序。
    /// </summary>
    /// <value>預設為 3。</value>
    public int MaxRestarts { get; set; } = 3;

    /// <summary>
    /// 取得或設定計算換手次數的時間範圍。
    /// </summary>
    /// <value>預設為 10 分鐘。</value>
    public TimeSpan RestartWindow { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// 取得或設定新程序等待前一個程序結束的上限；逾時後照常繼續啟動。
    /// </summary>
    /// <value>預設為 30 秒。</value>
    public TimeSpan PreviousProcessExitTimeout { get; set; } = TimeSpan.FromSeconds(30);

    internal void Validate() {
        ValidateTimeSpan(UnresponsiveTimeout, nameof(UnresponsiveTimeout));
        ValidateTimeSpan(ActiveOperationsTimeout, nameof(ActiveOperationsTimeout));
        ValidateTimeSpan(RestartWindow, nameof(RestartWindow));
        ValidateTimeSpan(PreviousProcessExitTimeout, nameof(PreviousProcessExitTimeout));
        ArgumentOutOfRangeException.ThrowIfLessThan(MaxRestarts, 1, nameof(MaxRestarts));
    }

    private static void ValidateTimeSpan(TimeSpan value, string name) {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value, TimeSpan.Zero, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxTimeSpan, name);
    }
}
