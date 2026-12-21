namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 還原時被略過的項目。
/// </summary>
public sealed record FileUndoSkip {
    /// <summary>
    /// 取得項目識別碼。
    /// </summary>
    /// <value>
    /// 找不到群組時為 <see cref="Guid.Empty" />。
    /// </value>
    public required Guid EntryId { get; init; }

    /// <summary>
    /// 取得項目的路徑。
    /// </summary>
    /// <value>
    /// 找不到群組時為空字串。
    /// </value>
    public required string Path { get; init; }

    /// <summary>
    /// 取得略過的原因。
    /// </summary>
    public required FileUndoSkipReason Reason { get; init; }
}
