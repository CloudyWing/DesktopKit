using Windows.Services.Store;
using static CloudyWing.DesktopKit.Store.IStoreQueryGateway;

namespace CloudyWing.DesktopKit.Store;

/// <summary>
/// 建立 <c>StoreContext</c> 並查詢 Store。有擁有者視窗時綁定該視窗。
/// </summary>
internal sealed class StoreQueryGateway : IStoreQueryGateway {
    private static readonly string[] ProductKinds = ["Application", "Game", "Durable", "Consumable", "UnmanagedConsumable"];

    public async Task<StoreLicenseSnapshot> GetAppLicenseAsync(nint ownerWindow, CancellationToken cancellationToken) {
        StoreContext context = CreateContext(ownerWindow);
        StoreAppLicense license = await context.GetAppLicenseAsync().AsTask(cancellationToken).ConfigureAwait(false);
        List<StoreAddOnSnapshot> addOns = [];
        foreach (KeyValuePair<string, StoreLicense> pair in license.AddOnLicenses) {
            addOns.Add(new StoreAddOnSnapshot(pair.Value.SkuStoreId, pair.Value.IsActive, pair.Value.ExpirationDate));
        }

        return new StoreLicenseSnapshot(license.IsActive, license.IsTrial, addOns);
    }

    public async Task<StoreProductQuerySnapshot> GetProductAsync(string storeId, nint ownerWindow, CancellationToken cancellationToken) {
        StoreContext context = CreateContext(ownerWindow);
        StoreProductQueryResult result = await context.GetStoreProductsAsync(ProductKinds, [storeId])
            .AsTask(cancellationToken)
            .ConfigureAwait(false);
        List<StoreProductSnapshot> products = [];
        foreach (StoreProduct product in result.Products.Values) {
            products.Add(new StoreProductSnapshot(product.StoreId, product.Title, product.Description, product.Price.FormattedPrice));
        }

        return new StoreProductQuerySnapshot(result.ExtendedError?.HResult, products);
    }

    private static StoreContext CreateContext(nint ownerWindow) {
        StoreContext context = StoreContext.GetDefault();
        if (ownerWindow != 0) {
            WinRT.Interop.InitializeWithWindow.Initialize(context, ownerWindow);
        }

        return context;
    }
}
