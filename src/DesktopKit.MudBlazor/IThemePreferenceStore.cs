namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 儲存主題模式偏好，由 App 注入。
/// </summary>
public interface IThemePreferenceStore {
    /// <summary>
    /// 同步讀取已儲存的主題模式，讓第一次繪製就能套用偏好。沒有儲存值時由實作決定回傳值。
    /// </summary>
    /// <returns>已儲存的主題模式。</returns>
    ThemeMode Load();

    /// <summary>
    /// 儲存主題模式。
    /// </summary>
    /// <param name="mode">要儲存的主題模式。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>代表儲存作業的工作。</returns>
    Task SaveAsync(ThemeMode mode, CancellationToken cancellationToken);
}
