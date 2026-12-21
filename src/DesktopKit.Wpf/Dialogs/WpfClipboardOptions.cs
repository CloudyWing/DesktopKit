namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="WpfClipboardService" /> 的選項，設定剪貼簿被其他程式占用時的重試策略。
/// </summary>
public sealed class WpfClipboardOptions {
    /// <summary>
    /// 取得或設定最多嘗試的次數，至少為 1，預設為 5。
    /// </summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>
    /// 取得或設定兩次嘗試之間的固定等待時間，不得為負，且不得超過約 49.7 天，預設為 100 毫秒。
    /// </summary>
    /// <value>預設的最壞額外等待約 400 毫秒，涵蓋短暫占用，不涵蓋長時間占用。</value>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMilliseconds(100);
}
