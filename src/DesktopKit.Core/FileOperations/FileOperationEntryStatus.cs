namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 操作紀錄中單一項目的狀態。
/// </summary>
public enum FileOperationEntryStatus {
    /// <summary>
    /// 已完成，可以還原。
    /// </summary>
    Done,

    /// <summary>
    /// 執行失敗，原因見 <see cref="FileOperationEntry.FailureReason" />。
    /// </summary>
    Failed,

    /// <summary>
    /// 已還原。
    /// </summary>
    Undone,

    /// <summary>
    /// 已完成但無法還原，例如刪除時資源回收筒無法容納而永久刪除。
    /// </summary>
    NotUndoable,

    /// <summary>
    /// 因取消而尚未執行。
    /// </summary>
    NotStarted
}
