using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Core;
using WinRtPurchaseStatus = global::Windows.Services.Store.StorePurchaseStatus;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 Windows 的 <c>StoreContext</c> 查詢 Store 授權並要求購買 Add-on。
/// </summary>
/// <remarks>
/// 一律以 <see cref="WindowsPackageIdentity.Current" /> 判定套件身分，不使用相依性注入的 <see cref="IPackageIdentity" />，
/// 因為 <c>StoreContext</c> 需要真實的套件身分。沒有套件身分時回傳 <see cref="StoreServiceStatus.Unavailable" />，不建立 <c>StoreContext</c>。
/// 任何 COM 或 WinRT 例外都回傳 <see cref="StoreServiceStatus.Failed" /> 或 <see cref="StorePurchaseStatus.Failed" />，不重試。
/// </remarks>
public sealed partial class WindowsStoreLicenseService : IStoreLicenseService {
    private readonly IPackageIdentity packageIdentity;
    private readonly IStoreContextGateway gateway;
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="WindowsStoreLicenseService" /> 類別的新執行個體。
    /// </summary>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    public WindowsStoreLicenseService(ILogger<WindowsStoreLicenseService>? logger = null)
        : this(WindowsPackageIdentity.Current, new StoreContextGateway(logger), logger) {
    }

    internal WindowsStoreLicenseService(
        IPackageIdentity packageIdentity,
        IStoreContextGateway gateway,
        ILogger<WindowsStoreLicenseService>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(packageIdentity);
        ArgumentNullException.ThrowIfNull(gateway);

        this.packageIdentity = packageIdentity;
        this.gateway = gateway;
        this.logger = logger ?? NullLogger<WindowsStoreLicenseService>.Instance;
    }

    /// <inheritdoc />
    public async Task<StoreAppLicenseResult> GetAppLicenseAsync(CancellationToken cancellationToken = default) {
        if (!packageIdentity.HasIdentity) {
            return Create(StoreServiceStatus.Unavailable);
        }

        try {
            StoreLicenseSnapshot snapshot = await gateway.GetAppLicenseAsync(cancellationToken).ConfigureAwait(false);
            List<StoreAddOnLicense> addOns = [];
            foreach (StoreAddOnSnapshot addOn in snapshot.AddOns.OrderBy(item => item.SkuStoreId, StringComparer.Ordinal)) {
                DateTimeOffset? expiration = addOn.ExpirationDate == DateTimeOffset.MaxValue ? null : addOn.ExpirationDate;
                addOns.Add(new StoreAddOnLicense {
                    SkuStoreId = addOn.SkuStoreId,
                    IsActive = addOn.IsActive,
                    ExpirationDate = expiration
                });
            }

            return new StoreAppLicenseResult {
                Status = StoreServiceStatus.Available,
                IsActive = snapshot.IsActive,
                IsTrial = snapshot.IsTrial,
                AddOnLicenses = addOns
            };
        } catch (Exception exception) when (exception is not OperationCanceledException) {
            LogLicenseFailed(exception, GetHResult(exception));
            return Create(StoreServiceStatus.Failed);
        }
    }

    /// <inheritdoc />
    public async Task<StorePurchaseResult> RequestPurchaseAsync(string storeId, CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeId);

        if (!packageIdentity.HasIdentity) {
            return new StorePurchaseResult { Status = StorePurchaseStatus.Unavailable };
        }

        try {
            WinRtPurchaseStatus status = await gateway.RequestPurchaseAsync(storeId, cancellationToken).ConfigureAwait(false);
            return new StorePurchaseResult { Status = MapPurchaseStatus(status) };
        } catch (Exception exception) when (exception is not OperationCanceledException) {
            LogPurchaseFailed(exception, GetHResult(exception));
            return new StorePurchaseResult { Status = StorePurchaseStatus.Failed };
        }
    }

    private static StoreAppLicenseResult Create(StoreServiceStatus status) {
        return new StoreAppLicenseResult { Status = status, IsActive = false, IsTrial = false, AddOnLicenses = [] };
    }

    private static int GetHResult(Exception exception) {
        return exception is COMException comException ? comException.HResult : exception.HResult;
    }

    private StorePurchaseStatus MapPurchaseStatus(WinRtPurchaseStatus status) {
        switch (status) {
            case WinRtPurchaseStatus.Succeeded:
                return StorePurchaseStatus.Succeeded;
            case WinRtPurchaseStatus.AlreadyPurchased:
                return StorePurchaseStatus.AlreadyPurchased;
            case WinRtPurchaseStatus.NotPurchased:
                return StorePurchaseStatus.NotPurchased;
            case WinRtPurchaseStatus.NetworkError:
                return StorePurchaseStatus.NetworkError;
            case WinRtPurchaseStatus.ServerError:
                return StorePurchaseStatus.ServerError;
            default:
                LogUnknownPurchaseStatus((int)status);
                return StorePurchaseStatus.Failed;
        }
    }

    [LoggerMessage(EventId = 4861, Level = LogLevel.Error, Message = "讀取 Store 授權失敗，HRESULT=0x{HResult:X8}。")]
    private partial void LogLicenseFailed(Exception exception, int hResult);

    [LoggerMessage(EventId = 4862, Level = LogLevel.Error, Message = "要求 Store 購買失敗，HRESULT=0x{HResult:X8}。")]
    private partial void LogPurchaseFailed(Exception exception, int hResult);

    [LoggerMessage(EventId = 4863, Level = LogLevel.Warning, Message = "Store 回傳無法辨識的購買狀態 {Status}，視為失敗。")]
    private partial void LogUnknownPurchaseStatus(int status);
}
