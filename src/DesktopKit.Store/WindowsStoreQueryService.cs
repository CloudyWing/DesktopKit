using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static CloudyWing.DesktopKit.Store.IStoreQueryGateway;

namespace CloudyWing.DesktopKit.Store;

/// <summary>
/// 以 Windows 的 <c>StoreContext</c> 查詢 Store 授權與商品，不依賴 WPF，可用於主控台程式。
/// </summary>
/// <remarks>
/// 一律以 <see cref="MsixPackageIdentity.Current" /> 判定套件身分。沒有套件身分時回傳
/// <see cref="StoreServiceStatus.Unavailable" /> 或 <see cref="StoreProductInfoStatus.Unavailable" />，不建立 <c>StoreContext</c>。
/// 任何 COM 或 WinRT 例外與逾時都回傳失敗狀態，不重試。實作尚未用真實 Store 驗證。
/// </remarks>
public sealed partial class WindowsStoreQueryService : IStoreQueryService {
    private const int PerpetualExpirationYear = 9999;

    private readonly IPackageIdentity packageIdentity;
    private readonly IStoreQueryGateway gateway;
    private readonly Func<CancellationToken, Task<nint>>? ownerWindowProvider;
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="WindowsStoreQueryService" /> 類別的新執行個體。
    /// </summary>
    /// <param name="ownerWindowProvider">
    /// 取得擁有者視窗代碼的方法；回傳 0 表示沒有視窗。未傳入時不綁定視窗。
    /// </param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    public WindowsStoreQueryService(
        Func<CancellationToken, Task<nint>>? ownerWindowProvider = null,
        ILogger? logger = null
    ) : this(MsixPackageIdentity.Current, new StoreQueryGateway(), ownerWindowProvider, logger) {
    }

    internal WindowsStoreQueryService(
        IPackageIdentity packageIdentity,
        IStoreQueryGateway gateway,
        Func<CancellationToken, Task<nint>>? ownerWindowProvider,
        ILogger? logger
    ) {
        ArgumentNullException.ThrowIfNull(packageIdentity);
        ArgumentNullException.ThrowIfNull(gateway);

        this.packageIdentity = packageIdentity;
        this.gateway = gateway;
        this.ownerWindowProvider = ownerWindowProvider;
        this.logger = logger ?? NullLogger.Instance;
    }

    /// <inheritdoc />
    public async Task<StoreAppLicenseResult> GetAppLicenseAsync(CancellationToken cancellationToken = default) {
        if (!packageIdentity.HasIdentity) {
            return Create(StoreServiceStatus.Unavailable);
        }

        cancellationToken.ThrowIfCancellationRequested();
        try {
            nint ownerWindow = await GetOwnerWindowAsync(cancellationToken).ConfigureAwait(false);
            StoreLicenseSnapshot snapshot = await gateway.GetAppLicenseAsync(ownerWindow, cancellationToken).ConfigureAwait(false);
            List<StoreAddOnLicense> addOns = [];
            foreach (StoreAddOnSnapshot addOn in snapshot.AddOns.OrderBy(item => item.SkuStoreId, StringComparer.Ordinal)) {
                // Store 以 9999 年 12 月 31 日表示沒有期限，時間部分不固定，因此只比較年份。
                bool isPerpetual = addOn.ExpirationDate.UtcDateTime.Year == PerpetualExpirationYear;
                addOns.Add(new StoreAddOnLicense {
                    SkuStoreId = addOn.SkuStoreId,
                    IsActive = addOn.IsActive,
                    ExpirationDate = isPerpetual ? null : addOn.ExpirationDate
                });
            }

            return new StoreAppLicenseResult {
                Status = StoreServiceStatus.Available,
                IsActive = snapshot.IsActive,
                IsTrial = snapshot.IsTrial,
                AddOnLicenses = addOns
            };
        } catch (Exception exception) when (
            exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested
        ) {
            LogLicenseFailed(exception, exception.HResult);
            return Create(StoreServiceStatus.Failed);
        }
    }

    /// <inheritdoc />
    public async Task<StoreProductInfoResult> GetProductInfoAsync(string storeId, CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeId);

        if (!packageIdentity.HasIdentity) {
            return new StoreProductInfoResult { Status = StoreProductInfoStatus.Unavailable };
        }

        cancellationToken.ThrowIfCancellationRequested();
        try {
            nint ownerWindow = await GetOwnerWindowAsync(cancellationToken).ConfigureAwait(false);
            StoreProductQuerySnapshot snapshot = await gateway.GetProductAsync(storeId, ownerWindow, cancellationToken)
                .ConfigureAwait(false);
            if (snapshot.ExtendedErrorHResult is int hResult) {
                LogProductFailed(null, hResult);
                return new StoreProductInfoResult { Status = StoreProductInfoStatus.Failed };
            }

            StoreProductSnapshot? product = snapshot.Products
                .FirstOrDefault(item => string.Equals(item.StoreId, storeId, StringComparison.OrdinalIgnoreCase));
            if (product is null) {
                return new StoreProductInfoResult { Status = StoreProductInfoStatus.NotFound };
            }

            return new StoreProductInfoResult {
                Status = StoreProductInfoStatus.Available,
                Product = new StoreProductInfo {
                    StoreId = product.StoreId,
                    Title = product.Title,
                    Description = product.Description,
                    FormattedPrice = product.FormattedPrice
                }
            };
        } catch (Exception exception) when (
            exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested
        ) {
            LogProductFailed(exception, exception.HResult);
            return new StoreProductInfoResult { Status = StoreProductInfoStatus.Failed };
        }
    }

    private static StoreAppLicenseResult Create(StoreServiceStatus status) {
        return new StoreAppLicenseResult { Status = status, IsActive = false, IsTrial = false, AddOnLicenses = [] };
    }

    private Task<nint> GetOwnerWindowAsync(CancellationToken cancellationToken) {
        return ownerWindowProvider?.Invoke(cancellationToken) ?? Task.FromResult<nint>(0);
    }

    [LoggerMessage(EventId = 4865, Level = LogLevel.Error, Message = "讀取 Store 授權失敗，HRESULT=0x{HResult:X8}。")]
    private partial void LogLicenseFailed(Exception exception, int hResult);

    [LoggerMessage(EventId = 4866, Level = LogLevel.Error, Message = "查詢 Store 商品失敗，HRESULT=0x{HResult:X8}。")]
    private partial void LogProductFailed(Exception? exception, int hResult);
}
