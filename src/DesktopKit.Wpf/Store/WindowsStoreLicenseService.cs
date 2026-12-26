using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Store;
using WinRtPurchaseStatus = global::Windows.Services.Store.StorePurchaseStatus;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 Windows 的 <c>StoreContext</c> 查詢 Store 授權並要求購買 Add-on。查詢不需要主視窗，購買需要。
/// </summary>
/// <remarks>
/// 一律以 <see cref="WindowsPackageIdentity.Current" /> 判定套件身分，不使用相依性注入的 <see cref="IPackageIdentity" />，
/// 因為 <c>StoreContext</c> 需要真實的套件身分。沒有套件身分時回傳 <see cref="StoreServiceStatus.Unavailable" />，不建立 <c>StoreContext</c>。
/// 授權查詢由 <see cref="WindowsStoreQueryService" /> 執行；有 WPF 主視窗時綁定該視窗。
/// 任何 COM 或 WinRT 例外都回傳 <see cref="StoreServiceStatus.Failed" /> 或 <see cref="StorePurchaseStatus.Failed" />，不重試。
/// </remarks>
public sealed partial class WindowsStoreLicenseService : IStoreLicenseService {
    private readonly IPackageIdentity packageIdentity;
    private readonly IStoreQueryService query;
    private readonly IStoreContextGateway purchaseGateway;
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="WindowsStoreLicenseService" /> 類別的新執行個體。
    /// </summary>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    public WindowsStoreLicenseService(ILogger<WindowsStoreLicenseService>? logger = null)
        : this(
            WindowsPackageIdentity.Current,
            new WindowsStoreQueryService(StoreOwnerWindow.GetHandleAsync, logger),
            new StoreContextGateway(logger),
            logger
        ) {
    }

    internal WindowsStoreLicenseService(
        IPackageIdentity packageIdentity,
        IStoreQueryService query,
        IStoreContextGateway purchaseGateway,
        ILogger<WindowsStoreLicenseService>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(packageIdentity);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(purchaseGateway);

        this.packageIdentity = packageIdentity;
        this.query = query;
        this.purchaseGateway = purchaseGateway;
        this.logger = logger ?? NullLogger<WindowsStoreLicenseService>.Instance;
    }

    /// <inheritdoc />
    public async Task<StoreAppLicenseResult> GetAppLicenseAsync(CancellationToken cancellationToken = default) {
        if (!packageIdentity.HasIdentity) {
            return Create(StoreServiceStatus.Unavailable);
        }

        return await query.GetAppLicenseAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<StorePurchaseResult> RequestPurchaseAsync(string storeId, CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeId);

        if (!packageIdentity.HasIdentity) {
            return new StorePurchaseResult { Status = StorePurchaseStatus.Unavailable };
        }

        try {
            WinRtPurchaseStatus status = await purchaseGateway.RequestPurchaseAsync(storeId, cancellationToken).ConfigureAwait(false);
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

    [LoggerMessage(EventId = 4867, Level = LogLevel.Error, Message = "要求 Store 購買失敗，HRESULT=0x{HResult:X8}。")]
    private partial void LogPurchaseFailed(Exception exception, int hResult);

    [LoggerMessage(EventId = 4863, Level = LogLevel.Warning, Message = "Store 回傳無法辨識的購買狀態 {Status}，視為失敗。")]
    private partial void LogUnknownPurchaseStatus(int status);
}
