namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// Store 商品查詢的結果。
/// </summary>
public sealed record StoreProductInfoResult {
    /// <summary>
    /// 取得查詢狀態。
    /// </summary>
    public required StoreProductInfoStatus Status { get; init; }

    /// <summary>
    /// 取得商品資訊；只有 <see cref="Status" /> 為 <see cref="StoreProductInfoStatus.Available" /> 時有值。
    /// </summary>
    public StoreProductInfo? Product { get; init; }
}
