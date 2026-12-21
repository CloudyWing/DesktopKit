namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 送到資源回收筒的結果。
/// </summary>
public sealed record RecycleResult {
    /// <summary>
    /// 取得結果類別。
    /// </summary>
    public required RecycleStatus Status { get; init; }

    /// <summary>
    /// 取得還原用的權杖。
    /// </summary>
    /// <value>
    /// 只有 <see cref="RecycleStatus.Recycled" /> 時有值，其餘為 <see langword="null" />。
    /// </value>
    public string? Token { get; init; }
}
