using WinRtPurchaseStatus = global::Windows.Services.Store.StorePurchaseStatus;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 包裝 Windows 的 <c>StoreContext</c>，讓授權與購買狀態映射可以不依賴套件身分測試。
/// </summary>
internal interface IStoreContextGateway {
    Task<StoreLicenseSnapshot> GetAppLicenseAsync(CancellationToken cancellationToken);

    Task<WinRtPurchaseStatus> RequestPurchaseAsync(string storeId, CancellationToken cancellationToken);
}

internal sealed record StoreLicenseSnapshot(bool IsActive, bool IsTrial, IReadOnlyList<StoreAddOnSnapshot> AddOns);

internal sealed record StoreAddOnSnapshot(string SkuStoreId, bool IsActive, DateTimeOffset ExpirationDate);
