namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 某一時間點單一具名作業的快照。
/// </summary>
public sealed record TrackedOperationSnapshot {
    /// <summary>
    /// 取得作業的識別碼。
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// 取得顯示給使用者的作業名稱。
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// 取得完成百分比（0 至 100）。
    /// </summary>
    /// <value>進度不確定時為 <see langword="null" />。</value>
    public int? Percent { get; init; }

    /// <summary>
    /// 取得顯示在進度旁的說明。
    /// </summary>
    /// <value>沒有說明時為 <see langword="null" />。</value>
    public string? Detail { get; init; }

    /// <summary>
    /// 取得一個值，用以指出是否已要求取消這個作業。
    /// </summary>
    public required bool IsCancellationRequested { get; init; }
}
