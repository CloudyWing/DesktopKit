namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 重建期間的環境快照，供 UI 執行緒沒有回應時由背景執行緒記錄。
/// </summary>
/// <param name="MonitorCount">螢幕數量；讀不到時為 <see langword="null" />。</param>
/// <param name="IsFrontBufferAvailable">畫面緩衝區是否可用；讀不到時為 <see langword="null" />。</param>
internal sealed record WebViewRebuildEnvironment(int? MonitorCount, bool? IsFrontBufferAvailable);
