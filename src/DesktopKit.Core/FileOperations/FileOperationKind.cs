namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 可復原檔案操作的種類。
/// </summary>
public enum FileOperationKind {
    /// <summary>
    /// 搬移檔案或資料夾。
    /// </summary>
    Move,

    /// <summary>
    /// 在同一個資料夾下重新命名檔案或資料夾。
    /// </summary>
    Rename,

    /// <summary>
    /// 複製檔案或資料夾；資料夾會遞迴複製。
    /// </summary>
    Copy,

    /// <summary>
    /// 把檔案或資料夾送到資源回收筒。
    /// </summary>
    Delete,

    /// <summary>
    /// 建立資料夾。
    /// </summary>
    CreateFolder
}
