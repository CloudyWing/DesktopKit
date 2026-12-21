namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新功能的選項。
/// </summary>
public sealed class DesktopKitUpdateOptions {
    /// <summary>
    /// 取得或設定是否啟用定時檢查，預設為 <see langword="false" />。
    /// </summary>
    public bool IsPeriodicCheckEnabled { get; set; }

    /// <summary>
    /// 取得或設定定時檢查的間隔，預設為 24 小時。
    /// </summary>
    public TimeSpan PeriodicCheckInterval { get; set; } = TimeSpan.FromHours(24);

    /// <summary>
    /// 取得或設定套用前等待 <see cref="IUpdateApplyGate" /> 的時間上限，預設為 30 秒。
    /// </summary>
    public TimeSpan ApplyGateTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// 取得或設定是否在 App 關閉時套用已下載的更新，預設為 <see langword="false" />。
    /// </summary>
    public bool ApplyUpdateOnExit { get; set; }

    /// <summary>
    /// 取得或設定尚未儲存使用者選擇時的預設下載方式，預設為 <see cref="UpdateDownloadMode.Automatic" />。
    /// </summary>
    public UpdateDownloadMode DefaultDownloadMode { get; set; } = UpdateDownloadMode.Automatic;
}
