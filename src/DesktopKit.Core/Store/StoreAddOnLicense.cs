namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 單一 Add-on 的授權。
/// </summary>
public sealed record StoreAddOnLicense {
    /// <summary>
    /// 取得 Add-on SKU 的 Store ID。
    /// </summary>
    public required string SkuStoreId { get; init; }

    /// <summary>
    /// 取得一個值，用以指出授權是否有效。
    /// </summary>
    public required bool IsActive { get; init; }

    /// <summary>
    /// 取得到期時間。
    /// </summary>
    /// <value>
    /// 永久授權為 <see langword="null" />。
    /// </value>
    public DateTimeOffset? ExpirationDate { get; init; }
}
