namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 項目執行失敗或無法還原的原因。
/// </summary>
public enum FileOperationFailureReason {
    /// <summary>
    /// 沒有失敗。
    /// </summary>
    None,

    /// <summary>
    /// 來源不存在。
    /// </summary>
    SourceMissing,

    /// <summary>
    /// 目的路徑已存在；正向操作一律不覆寫。
    /// </summary>
    DestinationExists,

    /// <summary>
    /// 沒有存取權限。
    /// </summary>
    AccessDenied,

    /// <summary>
    /// 資料夾跨磁碟區搬移，不執行。
    /// </summary>
    CrossVolumeFolderMove,

    /// <summary>
    /// 沒有可用的資源回收筒。
    /// </summary>
    RecycleBinUnavailable,

    /// <summary>
    /// 資源回收筒無法容納，已由使用者確認後永久刪除。
    /// </summary>
    PermanentlyDeleted,

    /// <summary>
    /// 使用者在永久刪除確認中取消，檔案未異動。
    /// </summary>
    UserCancelled,

    /// <summary>
    /// 其他 I/O 錯誤。
    /// </summary>
    IOError
}
