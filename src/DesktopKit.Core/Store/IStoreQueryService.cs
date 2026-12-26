namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 查詢 Microsoft Store 的授權與商品資訊，不需要主視窗，可用於主控台程式。
/// </summary>
/// <remarks>
/// 只有具備套件身分的 MSIX 版可以查詢；沒有套件身分時狀態為 <c>Unavailable</c>，不擲出例外。
/// 呼叫 Store 失敗（例如逾時或系統例外）時狀態為 <c>Failed</c>，不重試。離線時，授權查詢由 Windows 回傳裝置上快取的授權。
/// 查詢成功而尚未購買不是失敗。實作尚未用真實 Store 驗證。
/// </remarks>
public interface IStoreQueryService {
    /// <summary>
    /// 取得目前 App 的授權狀態、試用狀態與 Add-on 授權。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>
    /// 授權查詢結果。沒有套件身分時狀態為 <see cref="StoreServiceStatus.Unavailable" />；
    /// Store 呼叫失敗時為 <see cref="StoreServiceStatus.Failed" />；
    /// 查詢成功而未購買時狀態為 <see cref="StoreServiceStatus.Available" />，<see cref="StoreAppLicenseResult.IsActive" /> 為 <see langword="false" />。
    /// </returns>
    /// <exception cref="OperationCanceledException">查詢被取消。</exception>
    Task<StoreAppLicenseResult> GetAppLicenseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 以 Store ID 查詢與目前 App 關聯的商品，取得名稱、說明與格式化後的目前售價。
    /// </summary>
    /// <param name="storeId">Partner Center 提供的 Store ID。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>
    /// 商品查詢結果。沒有套件身分時狀態為 <see cref="StoreProductInfoStatus.Unavailable" />；
    /// 查詢成功但沒有這個商品時為 <see cref="StoreProductInfoStatus.NotFound" />；
    /// 呼叫 Store 失敗時為 <see cref="StoreProductInfoStatus.Failed" />。
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="storeId" /> 為 <see langword="null" /> 或空白。</exception>
    /// <exception cref="OperationCanceledException">查詢被取消。</exception>
    Task<StoreProductInfoResult> GetProductInfoAsync(string storeId, CancellationToken cancellationToken = default);
}
