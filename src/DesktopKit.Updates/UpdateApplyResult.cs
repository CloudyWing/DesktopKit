namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 套用更新的結果類別。
/// </summary>
public enum UpdateApplyStatus {
    /// <summary>
    /// 已開始套用。
    /// </summary>
    Started,

    /// <summary>
    /// 不需要套用而略過。
    /// </summary>
    Skipped,

    /// <summary>
    /// 沒有已就緒的更新。
    /// </summary>
    NotReady,

    /// <summary>
    /// 更新來源已變更，需重新檢查。
    /// </summary>
    SourceChanged,

    /// <summary>
    /// 被套用閘門拒絕。
    /// </summary>
    Blocked,

    /// <summary>
    /// 等待套用閘門逾時。
    /// </summary>
    TimedOut,

    /// <summary>
    /// 套用前 Hook 失敗。
    /// </summary>
    HookFailed,

    /// <summary>
    /// 呼叫端取消。
    /// </summary>
    Cancelled,

    /// <summary>
    /// 套用時發生錯誤，或無法取得自訂更新來源。
    /// </summary>
    Failed
}

/// <summary>
/// 套用更新的結果。
/// </summary>
public sealed record UpdateApplyResult {
    /// <summary>
    /// 取得結果類別。
    /// </summary>
    public required UpdateApplyStatus Status { get; init; }

    /// <summary>
    /// 取得未開始套用時顯示給使用者的原因。
    /// </summary>
    /// <value>預設為 <see langword="null" />。</value>
    public string? Reason { get; init; }
}
