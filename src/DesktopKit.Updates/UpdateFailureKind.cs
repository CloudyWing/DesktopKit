namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新流程失敗的類型，供畫面依失敗發生的步驟選用提示文字。
/// </summary>
public enum UpdateFailureKind {
    /// <summary>
    /// 沒有失敗，或失敗發生的步驟不明。
    /// </summary>
    None = 0,

    /// <summary>
    /// 檢查更新失敗，包含更新來源無法解析。
    /// </summary>
    Check = 1,

    /// <summary>
    /// 下載新版本失敗。
    /// </summary>
    Download = 2
}
