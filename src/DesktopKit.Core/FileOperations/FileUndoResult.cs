namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 還原的結果。
/// </summary>
public sealed record FileUndoResult {
    /// <summary>
    /// 取得成功還原的筆數。
    /// </summary>
    public required int RestoredCount { get; init; }

    /// <summary>
    /// 取得被略過的項目與原因。
    /// </summary>
    public required IReadOnlyList<FileUndoSkip> Skipped { get; init; }
}
