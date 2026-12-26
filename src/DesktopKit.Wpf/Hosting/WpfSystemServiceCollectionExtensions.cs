using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Store;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 註冊 WPF 系統服務實作的擴充方法。
/// </summary>
public static class WpfSystemServiceCollectionExtensions {
    /// <summary>
    /// 註冊檔案對話框、剪貼簿、外部啟動、Store 授權與查詢、資源回收筒的 WPF 實作。
    /// </summary>
    /// <remarks>
    /// 以 TryAdd 註冊 <see cref="IPackageIdentity" />（<see cref="WindowsPackageIdentity.Current" />）、<see cref="IFileDialogService" />、<see cref="IMultiFileDialogService" />、<see cref="IClipboardService" />、<see cref="IExternalLauncher" />、<see cref="IFileLauncher" />、<see cref="IStoreLicenseService" />、<see cref="IStoreQueryService" /> 與 <see cref="IRecycleBin" />，
    /// 其中 <see cref="IStoreQueryService" /> 的查詢在有主視窗時綁定主視窗。
    /// App 先註冊者優先；註冊時不做任何 I/O，<c>Application</c> 在實際使用服務時才需要存在。
    /// 不註冊 <see cref="IUserNotificationService" />：系統匣通知需要 <see cref="TrayIconService" />，由 App 以工廠方法註冊。
    /// </remarks>
    /// <param name="services">服務集合。</param>
    /// <returns>服務集合。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> 為 <see langword="null" />。</exception>
    public static IServiceCollection AddDesktopKitWpfSystemServices(this IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IPackageIdentity>(WindowsPackageIdentity.Current);
        services.TryAddSingleton<IFileDialogService, WpfFileDialogService>();
        services.TryAddSingleton<IMultiFileDialogService, WpfFileDialogService>();
        services.TryAddSingleton<IClipboardService, WpfClipboardService>();
        services.TryAddSingleton<IExternalLauncher, ShellExternalLauncher>();
        services.TryAddSingleton<IFileLauncher, ShellExternalLauncher>();
        services.TryAddSingleton<IStoreLicenseService, WindowsStoreLicenseService>();
        services.TryAddSingleton<IRecycleBin, ShellRecycleBin>();
        services.TryAddSingleton<IStoreQueryService>(provider => new WindowsStoreQueryService(
            StoreOwnerWindow.GetHandleAsync,
            provider.GetService<ILogger<WindowsStoreQueryService>>()
        ));

        return services;
    }
}
