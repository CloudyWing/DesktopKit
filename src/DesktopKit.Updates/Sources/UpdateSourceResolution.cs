namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新來源的解析結果。
/// </summary>
public sealed record UpdateSourceResolution {
    private UpdateSourceResolution(UpdateSourceSelection? selection, string? failureReason) {
        Selection = selection;
        FailureReason = failureReason;
    }

    /// <summary>
    /// 取得來源是否合規。
    /// </summary>
    public bool IsValid => Selection is not null;

    /// <summary>
    /// 取得合規時採用的來源，不合規時為 <see langword="null" />。
    /// </summary>
    public UpdateSourceSelection? Selection { get; }

    /// <summary>
    /// 取得不合規時顯示給使用者的原因，合規時為 <see langword="null" />。
    /// </summary>
    public string? FailureReason { get; }

    /// <summary>
    /// 建立合規的解析結果。
    /// </summary>
    /// <param name="selection">採用的來源。</param>
    /// <returns>解析結果。</returns>
    public static UpdateSourceResolution Success(UpdateSourceSelection selection) {
        ArgumentNullException.ThrowIfNull(selection);
        return new UpdateSourceResolution(selection, null);
    }

    /// <summary>
    /// 建立不合規的解析結果。
    /// </summary>
    /// <param name="reason">顯示給使用者的原因。</param>
    /// <returns>解析結果。</returns>
    public static UpdateSourceResolution Failure(string reason) {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new UpdateSourceResolution(null, reason);
    }
}
