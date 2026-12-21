namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 啟動失敗處理的選項。
/// </summary>
public sealed class StartupGuardOptions {
    /// <summary>
    /// 取得或設定啟動失敗訊息的標題，預設文字依 UI 語系。
    /// </summary>
    public string FailureTitle { get; set; } = WpfTexts.StartupFailureTitle;

    /// <summary>
    /// 取得或設定啟動失敗時顯示給使用者的訊息，預設文字依 UI 語系。不會包含例外細節。
    /// </summary>
    public string FailureMessage { get; set; } = WpfTexts.StartupFailureMessage;

    /// <summary>
    /// 取得或設定啟動逾時時顯示給使用者的訊息，預設文字依 UI 語系。
    /// </summary>
    public string TimedOutMessage { get; set; } = WpfTexts.StartupTimedOutMessage;

    /// <summary>
    /// 取得或設定啟動失敗後的結束碼，預設為 1。
    /// </summary>
    public int ExitCode { get; set; } = 1;

    /// <summary>
    /// 取得或設定啟動作業的時間上限，預設為 <see langword="null" />，表示不逾時。只套用於 <see cref="StartupGuard.RunAsync" />。
    /// 必須大於零，且不得超過約 49.7 天（<see cref="uint.MaxValue" /> - 1 毫秒），要表示不逾時請保持 <see langword="null" />。
    /// </summary>
    public TimeSpan? Timeout { get; set; }

    internal void Validate() {
        ArgumentException.ThrowIfNullOrWhiteSpace(FailureTitle);
        ArgumentException.ThrowIfNullOrWhiteSpace(FailureMessage);
        ArgumentException.ThrowIfNullOrWhiteSpace(TimedOutMessage);
        if (Timeout.HasValue) {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(Timeout.Value, TimeSpan.Zero);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(Timeout.Value, TimerLimits.Max);
        }
    }
}
