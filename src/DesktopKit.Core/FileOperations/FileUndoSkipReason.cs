namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 還原時略過某個項目的原因。
/// </summary>
public enum FileUndoSkipReason {
    /// <summary>
    /// 原路徑已被其他項目占用，為避免覆寫而略過。
    /// </summary>
    OriginalPathOccupied,

    /// <summary>
    /// 操作結果在操作之後被修改過。
    /// </summary>
    TargetChanged,

    /// <summary>
    /// 操作結果已不存在。
    /// </summary>
    TargetMissing,

    /// <summary>
    /// 資料夾內仍有內容，不能刪除。
    /// </summary>
    FolderNotEmpty,

    /// <summary>
    /// 項目已經還原過。
    /// </summary>
    AlreadyUndone,

    /// <summary>
    /// 項目無法還原，例如已永久刪除或尚未執行。
    /// </summary>
    NotUndoable,

    /// <summary>
    /// 找不到指定的群組、項目，或資源回收筒中已找不到該項目。
    /// </summary>
    NotFound,

    /// <summary>
    /// 還原時發生錯誤。
    /// </summary>
    Failed
}
