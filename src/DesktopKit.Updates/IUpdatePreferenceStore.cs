namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 儲存「自動檢查更新」與「下載方式」偏好，由 App 注入。
/// </summary>
public interface IUpdatePreferenceStore {
    /// <summary>
    /// 同步讀取「自動檢查更新」偏好，沒有儲存值時由實作決定預設值。
    /// </summary>
    /// <returns>是否啟用自動檢查。</returns>
    bool LoadAutoCheckEnabled();

    /// <summary>
    /// 儲存「自動檢查更新」偏好。
    /// </summary>
    /// <param name="enabled">是否啟用自動檢查。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>代表儲存作業的工作。</returns>
    Task SaveAutoCheckEnabledAsync(bool enabled, CancellationToken cancellationToken);

    /// <summary>
    /// 同步讀取「下載方式」偏好。
    /// </summary>
    /// <returns>已儲存的下載方式；尚未儲存時為 <see langword="null" />，此時改用 <see cref="DesktopKitUpdateOptions.DefaultDownloadMode" />。</returns>
    UpdateDownloadMode? LoadDownloadMode();

    /// <summary>
    /// 儲存「下載方式」偏好。
    /// </summary>
    /// <param name="mode">下載方式。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>代表儲存作業的工作。</returns>
    Task SaveDownloadModeAsync(UpdateDownloadMode mode, CancellationToken cancellationToken);
}
