namespace CloudyWing.DesktopKit.Store;

/// <summary>
/// 包裝 Windows 的 <c>StoreContext</c> 查詢，讓狀態對應可以不依賴套件身分測試。
/// </summary>
internal interface IStoreQueryGateway {
    /// <param name="ownerWindow">擁有者視窗代碼；0 表示沒有視窗。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    Task<StoreLicenseSnapshot> GetAppLicenseAsync(nint ownerWindow, CancellationToken cancellationToken);

    /// <param name="storeId">要查詢的 Store ID。</param>
    /// <param name="ownerWindow">擁有者視窗代碼；0 表示沒有視窗。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    Task<StoreProductQuerySnapshot> GetProductAsync(string storeId, nint ownerWindow, CancellationToken cancellationToken);

    internal sealed record StoreLicenseSnapshot(bool IsActive, bool IsTrial, IReadOnlyList<StoreAddOnSnapshot> AddOns);

    internal sealed record StoreAddOnSnapshot(string SkuStoreId, bool IsActive, DateTimeOffset ExpirationDate);

    internal sealed record StoreProductQuerySnapshot(int? ExtendedErrorHResult, IReadOnlyList<StoreProductSnapshot> Products);

    internal sealed record StoreProductSnapshot(string StoreId, string Title, string Description, string FormattedPrice);
}
