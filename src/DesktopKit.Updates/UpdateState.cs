namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新流程的目前狀態。
/// </summary>
public sealed record UpdateState {
    /// <summary>
    /// 取得目前階段。
    /// </summary>
    public required UpdatePhase Phase { get; init; }

    /// <summary>
    /// 取得目前版本。
    /// </summary>
    public required string CurrentVersion { get; init; }

    /// <summary>
    /// 取得可用或已就緒的新版本。
    /// </summary>
    /// <value>
    /// 沒有時為 <see langword="null" />。
    /// </value>
    public string? AvailableVersion { get; init; }

    /// <summary>
    /// 取得下載進度，值為 0 至 100。
    /// </summary>
    /// <value>
    /// 預設為 0。
    /// </value>
    public int DownloadPercent { get; init; }

    /// <summary>
    /// 取得失敗時顯示給使用者的原因。
    /// </summary>
    /// <value>
    /// 沒有失敗時為 <see langword="null" />。
    /// </value>
    public string? FailureReason { get; init; }

    /// <summary>
    /// 取得新版本的版本說明。
    /// </summary>
    /// <value>
    /// 沒有新版本或來源未提供時為 <see langword="null" />。
    /// </value>
    public string? ReleaseNotes { get; init; }

    /// <summary>
    /// 取得失敗的類型，<see cref="Phase" /> 為 <see cref="UpdatePhase.Failed" /> 以外時為 <see cref="UpdateFailureKind.None" />。
    /// </summary>
    /// <value>預設為 <see cref="UpdateFailureKind.None" />。</value>
    public UpdateFailureKind FailureKind { get; init; }
}
