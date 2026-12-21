namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 停止接受新作業時的選項。日後新增選項以屬性加入，不改變 <see cref="IBusyCoordinator.StopAccepting(StopAcceptingOptions?)" /> 的簽章。
/// </summary>
public sealed record StopAcceptingOptions {
    /// <summary>
    /// 取得一個值，用以指出是否一併取消進行中作業租約的權杖。
    /// </summary>
    /// <value>預設為 <see langword="true" />。</value>
    public bool CancelActiveOperations { get; init; } = true;
}
