namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 某一時間點進行中作業的快照。
/// </summary>
public sealed record OperationActivity {
    /// <summary>
    /// 取得進行中的作業總數，含未具名作業與等待同鍵序列化的作業，與 <see cref="IBusyCoordinator.ActiveOperationCount" /> 同值。
    /// </summary>
    public required int ActiveOperationCount { get; init; }

    /// <summary>
    /// 取得具名作業的快照，依登記先後排序。
    /// </summary>
    public required IReadOnlyList<TrackedOperationSnapshot> TrackedOperations { get; init; }
}
