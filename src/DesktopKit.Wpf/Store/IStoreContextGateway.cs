using WinRtPurchaseStatus = global::Windows.Services.Store.StorePurchaseStatus;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 包裝 Windows 的 <c>StoreContext</c> 購買要求，讓購買狀態對應可以不依賴套件身分測試。
/// </summary>
internal interface IStoreContextGateway {
    Task<WinRtPurchaseStatus> RequestPurchaseAsync(string storeId, CancellationToken cancellationToken);
}
