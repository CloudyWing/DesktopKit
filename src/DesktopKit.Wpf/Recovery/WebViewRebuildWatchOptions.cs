namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 重建監看的時間設定。
/// </summary>
internal sealed record WebViewRebuildWatchOptions {
    /// <summary>
    /// 取得探測 UI 執行緒的週期。
    /// </summary>
    internal TimeSpan ProbeInterval { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// 取得探測等待多久沒有被處理時判定 UI 執行緒沒有回應。
    /// </summary>
    internal TimeSpan UnresponsiveThreshold { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// 取得兩次探測週期的間隔超過多久時視為系統睡眠後恢復。
    /// </summary>
    internal TimeSpan ResumeGap { get; init; } = TimeSpan.FromSeconds(5);
}
