namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 從資源回收筒還原的結果，含狀態與還原失敗後項目重新送回資源回收筒時的新權杖。
/// </summary>
public sealed record RecycleRestoreOutcome {
    /// <summary>
    /// 取得結果類別。
    /// </summary>
    public required RecycleRestoreResult Status { get; init; }

    /// <summary>
    /// 取得新的還原權杖。
    /// </summary>
    /// <value>
    /// 只有項目已重新送回資源回收筒（例如還原時原路徑被占用）時有值，
    /// 呼叫端須以它取代原本保存的權杖，之後才能再還原該項目。其餘情況為 <see langword="null" />，原權杖維持有效或已無法使用。
    /// </value>
    public string? Token { get; init; }
}
