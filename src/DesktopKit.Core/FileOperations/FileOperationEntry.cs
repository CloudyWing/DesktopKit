namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 操作紀錄中的單一項目。
/// </summary>
public sealed record FileOperationEntry {
    /// <summary>
    /// 取得項目識別碼。
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// 取得操作種類。
    /// </summary>
    public required FileOperationKind Kind { get; init; }

    /// <summary>
    /// 取得來源路徑。
    /// </summary>
    /// <value>
    /// 建立資料夾時為該資料夾。
    /// </value>
    public required string SourcePath { get; init; }

    /// <summary>
    /// 取得目的路徑。
    /// </summary>
    /// <value>
    /// 刪除與建立資料夾時為 <see langword="null" />。
    /// </value>
    public string? DestinationPath { get; init; }

    /// <summary>
    /// 取得項目狀態。
    /// </summary>
    public required FileOperationEntryStatus Status { get; init; }

    /// <summary>
    /// 取得失敗或無法還原的原因。
    /// </summary>
    /// <value>
    /// 沒有時為 <see cref="FileOperationFailureReason.None" />。
    /// </value>
    public required FileOperationFailureReason FailureReason { get; init; }
}
