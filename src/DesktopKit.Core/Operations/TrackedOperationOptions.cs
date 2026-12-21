namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 登記具名作業時的選項。日後新增選項以屬性加入，不改變 <see cref="IOperationTracker.BeginTrackedOperationAsync(string, TrackedOperationOptions?, CancellationToken)" /> 的簽章。
/// </summary>
public sealed record TrackedOperationOptions {
    /// <summary>
    /// 取得序列化的鍵。為 <see langword="null" /> 時不限制並行；非 <see langword="null" /> 時同鍵作業序列化，不同鍵並行，鍵以序數（ordinal）比較。
    /// </summary>
    /// <value>預設為 <see langword="null" />。</value>
    public string? Key { get; init; }
}
