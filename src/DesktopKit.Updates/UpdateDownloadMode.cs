namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 檢查到新版本後的下載方式。
/// </summary>
public enum UpdateDownloadMode {
    /// <summary>
    /// 檢查到新版本後自動下載。
    /// </summary>
    Automatic,

    /// <summary>
    /// 檢查到新版本後停在可用狀態，由使用者決定是否下載；該版本已下載並等待重新啟動套用時直接進入就緒狀態。
    /// </summary>
    Manual
}
