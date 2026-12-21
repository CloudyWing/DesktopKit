namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 購買要求的結果。
/// </summary>
public sealed record StorePurchaseResult {
    /// <summary>
    /// 取得結果類別。
    /// </summary>
    public required StorePurchaseStatus Status { get; init; }
}
