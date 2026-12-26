namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// Store 商品的名稱、說明與目前售價。
/// </summary>
public sealed record StoreProductInfo {
    /// <summary>
    /// 取得商品的 Store ID。
    /// </summary>
    public required string StoreId { get; init; }

    /// <summary>
    /// 取得商品名稱。
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// 取得商品說明，Store 沒有提供時為空字串。
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// 取得 Store 依使用者市場格式化的目前售價。
    /// </summary>
    /// <remarks>只供顯示，不可解析為數值。</remarks>
    public required string FormattedPrice { get; init; }
}
