using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Store;

/// <summary>
/// 註冊不依賴 WPF 的 Store 服務。
/// </summary>
public static class StoreServiceCollectionExtensions {
    /// <summary>
    /// 註冊 <see cref="IPackageIdentity" /> 與 <see cref="IStoreQueryService" />。已註冊的服務保留原註冊。
    /// </summary>
    /// <param name="services">服務集合。</param>
    /// <returns>傳入的服務集合。</returns>
    /// <remarks>
    /// 查詢服務不綁定視窗。WPF App 使用 <c>AddDesktopKitWpfSystemServices</c>，其查詢會帶主視窗。
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> 為 <see langword="null" />。</exception>
    public static IServiceCollection AddDesktopKitStore(this IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IPackageIdentity>(MsixPackageIdentity.Current);
        services.TryAddSingleton<IStoreQueryService>(provider => new WindowsStoreQueryService(
            logger: provider.GetService<ILogger<WindowsStoreQueryService>>()
        ));
        return services;
    }
}
