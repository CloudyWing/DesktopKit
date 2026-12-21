namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// App 授權查詢的結果。
/// </summary>
public sealed record StoreAppLicenseResult {
    /// <summary>
    /// 取得服務狀態。
    /// </summary>
    /// <value>
    /// 不是 <see cref="StoreServiceStatus.Available" /> 時，其餘屬性為預設值。
    /// </value>
    public required StoreServiceStatus Status { get; init; }

    /// <summary>
    /// 取得一個值，用以指出 App 授權是否有效。
    /// </summary>
    public required bool IsActive { get; init; }

    /// <summary>
    /// 取得一個值，用以指出是否為試用授權。
    /// </summary>
    public required bool IsTrial { get; init; }

    /// <summary>
    /// 取得 Add-on 授權清單，依 SKU Store ID 排序。
    /// </summary>
    /// <value>
    /// 沒有 Add-on 時為空清單。
    /// </value>
    public required IReadOnlyList<StoreAddOnLicense> AddOnLicenses { get; init; }
}
