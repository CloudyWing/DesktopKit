namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 一次執行的一組操作與其結果。
/// </summary>
public sealed record FileOperationGroup {
    /// <summary>
    /// 取得群組識別碼。
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// 取得顯示名稱。
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// 取得建立時間。
    /// </summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// 取得依執行順序排列的項目。
    /// </summary>
    public required IReadOnlyList<FileOperationEntry> Entries { get; init; }

    /// <summary>
    /// 取得成功的筆數：狀態為已完成、已還原或無法還原（已永久刪除）的項目。
    /// </summary>
    public int SucceededCount => Entries.Count(entry => entry.Status is FileOperationEntryStatus.Done
        or FileOperationEntryStatus.Undone
        or FileOperationEntryStatus.NotUndoable);

    /// <summary>
    /// 取得失敗的筆數。
    /// </summary>
    public int FailedCount => Entries.Count(entry => entry.Status == FileOperationEntryStatus.Failed);

    /// <summary>
    /// 取得狀態為已完成、可嘗試還原的筆數。
    /// </summary>
    /// <remarks>
    /// 實際還原時仍可能因檔案在之後被變更而略過。
    /// </remarks>
    public int UndoableCount => Entries.Count(entry => entry.Status == FileOperationEntryStatus.Done);
}
