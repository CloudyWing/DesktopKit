namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 執行一組檔案操作時的一次進度回報。
/// </summary>
public sealed record FileOperationProgress {
    /// <summary>
    /// 取得本次執行的項目總數。
    /// </summary>
    public required int TotalCount { get; init; }

    /// <summary>
    /// 取得已得到結果的項目數，等於 <see cref="SucceededCount" /> 與 <see cref="FailedCount" /> 之和。
    /// </summary>
    public required int ProcessedCount { get; init; }

    /// <summary>
    /// 取得成功的項目數，包含無法還原（已永久刪除）的項目。
    /// </summary>
    public required int SucceededCount { get; init; }

    /// <summary>
    /// 取得失敗的項目數。
    /// </summary>
    public required int FailedCount { get; init; }
}
