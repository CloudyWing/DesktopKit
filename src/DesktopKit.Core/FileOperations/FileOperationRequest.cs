namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 一次要執行的一組檔案操作。
/// </summary>
public sealed class FileOperationRequest {
    /// <summary>
    /// 取得顯示在操作紀錄的名稱。
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// 取得依序執行的操作；至少要有一項。
    /// </summary>
    public required IReadOnlyList<FileOperation> Operations { get; init; }
}
