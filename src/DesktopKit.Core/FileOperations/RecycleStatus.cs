namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 送到資源回收筒的結果類別。
/// </summary>
public enum RecycleStatus {
    /// <summary>
    /// 已送到資源回收筒，可以還原。
    /// </summary>
    Recycled,

    /// <summary>
    /// 資源回收筒無法容納，已由使用者確認後永久刪除。
    /// </summary>
    PermanentlyDeleted,

    /// <summary>
    /// 使用者取消，項目未異動。
    /// </summary>
    Cancelled,

    /// <summary>
    /// 操作失敗。
    /// </summary>
    Failed
}
