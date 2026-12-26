namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 拖放項目未被接受的原因。
/// </summary>
public enum FileDropRejectionReason {
    /// <summary>
    /// 副檔名不在允許清單。
    /// </summary>
    ExtensionNotAllowed,

    /// <summary>
    /// 不接受資料夾。
    /// </summary>
    FolderNotAllowed,

    /// <summary>
    /// 項目沒有可用的磁碟路徑。
    /// </summary>
    PathUnavailable
}
