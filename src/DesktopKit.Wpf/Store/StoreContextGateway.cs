using System.Windows;
using System.Windows.Interop;
using global::Windows.Services.Store;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using WinRtPurchaseStatus = global::Windows.Services.Store.StorePurchaseStatus;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 在 WPF UI 執行緒建立 <c>StoreContext</c> 並綁定主視窗，再呼叫 Store。
/// </summary>
internal sealed partial class StoreContextGateway : IStoreContextGateway {
    private readonly ILogger logger;

    public StoreContextGateway(ILogger? logger = null) {
        this.logger = logger ?? NullLogger.Instance;
    }

    public Task<StoreLicenseSnapshot> GetAppLicenseAsync(CancellationToken cancellationToken) {
        return RunOnUiThreadAsync(
            async () => {
                StoreContext context = CreateContext();
                StoreAppLicense license = await context.GetAppLicenseAsync();
                List<StoreAddOnSnapshot> addOns = [];
                foreach (KeyValuePair<string, StoreLicense> pair in license.AddOnLicenses) {
                    addOns.Add(new StoreAddOnSnapshot(pair.Value.SkuStoreId, pair.Value.IsActive, pair.Value.ExpirationDate));
                }

                return new StoreLicenseSnapshot(license.IsActive, license.IsTrial, addOns);
            },
            cancellationToken
        );
    }

    public Task<WinRtPurchaseStatus> RequestPurchaseAsync(string storeId, CancellationToken cancellationToken) {
        return RunOnUiThreadAsync(
            async () => {
                StoreContext context = CreateContext();
                StorePurchaseResult result = await context.RequestPurchaseAsync(storeId);
                if (result.ExtendedError is { } extendedError) {
                    // 結果只回傳狀態，錯誤細節只寫入記錄，供診斷購買失敗的原因。
                    LogPurchaseExtendedError(extendedError, result.Status.ToString(), extendedError.HResult);
                }

                return result.Status;
            },
            cancellationToken
        );
    }

    [LoggerMessage(EventId = 4864, Level = LogLevel.Warning, Message = "Store 購買要求回傳延伸錯誤，狀態 {Status}，HRESULT=0x{HResult:X8}。")]
    private partial void LogPurchaseExtendedError(Exception exception, string status, int hResult);

    private static async Task<T> RunOnUiThreadAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken) {
        Application application = Application.Current
            ?? throw new InvalidOperationException("沒有 WPF Application，無法取得主視窗。");

        Task<T> task = await application.Dispatcher
            .InvokeAsync(action, System.Windows.Threading.DispatcherPriority.Normal, cancellationToken)
            .Task
            .ConfigureAwait(false);
        return await task.ConfigureAwait(false);
    }

    // StoreContext 必須在 UI 執行緒建立並綁定主視窗 handle，否則購買對話框無法顯示。
    private static StoreContext CreateContext() {
        Window? window = Application.Current?.MainWindow;
        nint handle = window is null ? 0 : new WindowInteropHelper(window).Handle;
        if (handle == 0) {
            throw new InvalidOperationException("無法取得主視窗 handle，Store 對話框需要綁定主視窗。");
        }

        StoreContext context = StoreContext.GetDefault();
        WinRT.Interop.InitializeWithWindow.Initialize(context, handle);
        return context;
    }
}
