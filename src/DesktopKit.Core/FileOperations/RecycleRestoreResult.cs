namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 從資源回收筒還原的結果。
/// </summary>
public enum RecycleRestoreResult {
    /// <summary>
    /// 已還原到原路徑。
    /// </summary>
    Restored,

    /// <summary>
    /// 原路徑已被占用，未還原。
    /// </summary>
    OriginalPathOccupied,

    /// <summary>
    /// 資源回收筒中找不到該項目，或權杖無法解碼。
    /// </summary>
    NotFound,

    /// <summary>
    /// 還原失敗。
    /// </summary>
    Failed
}
