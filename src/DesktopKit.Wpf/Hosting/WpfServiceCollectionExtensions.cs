using Microsoft.Extensions.DependencyInjection;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 註冊 WPF 宿主所需服務的擴充方法。
/// </summary>
public static class WpfServiceCollectionExtensions {
    /// <summary>
    /// 註冊 WPF BlazorWebView 所需的服務，可選擇啟用開發人員工具。
    /// </summary>
    /// <remarks>
    /// 註冊時不做任何 I/O，也不註冊其他服務；記錄服務由 App 的 <c>AddLogging</c> 負責。
    /// </remarks>
    /// <param name="services">服務集合。</param>
    /// <param name="configure">調整選項的委派。</param>
    /// <returns>服務集合。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> 為 <see langword="null" />。</exception>
    public static IServiceCollection AddDesktopKitWpf(
        this IServiceCollection services,
        Action<DesktopKitWpfOptions>? configure = null
    ) {
        ArgumentNullException.ThrowIfNull(services);

        DesktopKitWpfOptions options = new();
        configure?.Invoke(options);

        services.AddWpfBlazorWebView();
        if (options.AreDevToolsEnabled) {
            services.AddBlazorWebViewDeveloperTools();
        }

        return services;
    }
}
