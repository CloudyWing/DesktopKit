namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 查詢 Microsoft Store 的 App 授權，並要求購買 Add-on。
/// </summary>
/// <remarks>
/// 只有具備套件身分的 MSIX 版可以使用；其他情況回傳 <see cref="StoreServiceStatus.Unavailable" />，不擲出例外。
/// 查詢授權不需要主視窗，要求購買需要。只要查詢授權的主控台程式可以使用 <see cref="IStoreQueryService" />。
/// </remarks>
public interface IStoreLicenseService {
    /// <summary>
    /// 取得目前 App 的授權狀態、試用狀態與 Add-on 授權。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>授權查詢結果；沒有套件身分時狀態為 <see cref="StoreServiceStatus.Unavailable" />，Store 呼叫失敗時為 <see cref="StoreServiceStatus.Failed" />。</returns>
    Task<StoreAppLicenseResult> GetAppLicenseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 要求購買指定的 Store 商品，由 Store 顯示購買對話框。
    /// </summary>
    /// <param name="storeId">Partner Center 提供的 Store ID。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>購買結果。</returns>
    /// <exception cref="ArgumentException"><paramref name="storeId" /> 為 <see langword="null" /> 或空白。</exception>
    Task<StorePurchaseResult> RequestPurchaseAsync(string storeId, CancellationToken cancellationToken = default);
}
