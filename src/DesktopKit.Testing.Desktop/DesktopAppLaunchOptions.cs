using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 以 <see cref="DesktopAppSession.Launch" /> 或 <see cref="DesktopAppSession.LaunchMinimized" /> 啟動受測 App 的選項。
/// </summary>
public sealed class DesktopAppLaunchOptions {
    // System.Threading.Timer、CancellationTokenSource 與 Task.Delay 的時間上限為 uint.MaxValue - 1 毫秒（約 49.7 天）。
    private static readonly TimeSpan MaxTimerDelay = TimeSpan.FromMilliseconds(uint.MaxValue - 1d);

    // 輪詢間隔交給 FlaUI 的 Retry，Retry 以 Thread.Sleep(TimeSpan) 等待，其上限為 int.MaxValue 毫秒（約 24.8 天）。
    private static readonly TimeSpan MaxSleepDelay = TimeSpan.FromMilliseconds(int.MaxValue);

    /// <summary>
    /// 取得受測 App 的執行檔路徑。
    /// </summary>
    public required string ExecutablePath { get; init; }

    /// <summary>
    /// 取得或設定傳給受測 App 的命令列參數。
    /// </summary>
    public IReadOnlyList<string> Arguments { get; set; } = [];

    /// <summary>
    /// 取得額外傳給受測處理序的環境變數，優先於工作階段設定的變數。
    /// </summary>
    public IDictionary<string, string> EnvironmentVariables { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 取得或設定暫存根目錄名稱，工作階段的暫存目錄位於 <c>%TEMP%\&lt;名稱&gt;\&lt;Guid&gt;</c>。
    /// </summary>
    /// <value>預設為 <c>DesktopKit.UiTests</c>。</value>
    public string TemporaryRootName { get; set; } = "DesktopKit.UiTests";

    /// <summary>
    /// 取得或設定截圖輸出目錄；為 <see langword="null" /> 時使用 <c>%TEMP%\&lt;TemporaryRootName&gt;\screenshots</c>，截圖不隨工作階段刪除。
    /// </summary>
    public string? ScreenshotDirectory { get; set; }

    /// <summary>
    /// 取得或設定導向使用者資料目錄的環境變數名稱。
    /// </summary>
    /// <value>預設為 <see cref="DesktopKitEnvironmentVariables.UserDataDirectory" />。</value>
    public string UserDataDirectoryVariable { get; set; } = DesktopKitEnvironmentVariables.UserDataDirectory;

    /// <summary>
    /// 取得或設定啟動完成標記的環境變數名稱。
    /// </summary>
    /// <value>預設為 <see cref="DesktopKitEnvironmentVariables.StartupMarker" />。</value>
    public string StartupMarkerVariable { get; set; } = DesktopKitEnvironmentVariables.StartupMarker;

    /// <summary>
    /// 取得或設定啟動的逾時時間：<see cref="DesktopAppSession.Launch" /> 等待啟動完成標記與主視窗，
    /// <see cref="DesktopAppSession.LaunchMinimized" /> 等待初次顯示完成訊號；
    /// 也是 <see cref="DesktopAppSession.RestoreMainWindow" /> 的預設逾時時間。
    /// </summary>
    /// <value>預設為 60 秒。必須大於零，且不得超過約 49.7 天。</value>
    public TimeSpan StartupTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// 取得或設定等待處理序在關閉主視窗之後結束的逾時時間。
    /// </summary>
    /// <value>預設為 45 秒。必須大於零，且不得超過約 49.7 天。</value>
    public TimeSpan ShutdownTimeout { get; set; } = TimeSpan.FromSeconds(45);

    /// <summary>
    /// 取得或設定輪詢間隔。
    /// </summary>
    /// <value>預設為 250 毫秒。必須大於零，且不得超過約 24.8 天。</value>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMilliseconds(250);

    internal void Validate() {
        ArgumentException.ThrowIfNullOrWhiteSpace(ExecutablePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(TemporaryRootName);
        // . 與 .. 不含檔名不允許的字元，但會使暫存目錄落在系統暫存目錄本身或其上層。
        if (TemporaryRootName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || TemporaryRootName is "." or "..") {
            throw new ArgumentException("TemporaryRootName 不可為 . 或 ..，也不可含檔名不允許的字元。", nameof(TemporaryRootName));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(UserDataDirectoryVariable);
        ArgumentException.ThrowIfNullOrWhiteSpace(StartupMarkerVariable);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(StartupTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(StartupTimeout, MaxTimerDelay);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ShutdownTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ShutdownTimeout, MaxTimerDelay);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(PollInterval, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(PollInterval, MaxSleepDelay);
    }
}
