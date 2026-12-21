using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 註冊以忙碌協調器為依據的更新套用閘門的 <see cref="IServiceCollection" /> 擴充方法。
/// </summary>
public static class UpdateApplyGateServiceCollectionExtensions {
    /// <summary>
    /// 註冊 <see cref="BusyCoordinatorUpdateApplyGate" /> 作為 <see cref="IUpdateApplyGate" />。
    /// </summary>
    /// <remarks>
    /// 與 <c>AddDesktopKitUpdates</c> 的呼叫順序無關：本方法會移除後者以 TryAdd 註冊的預設閘門。
    /// App 已註冊自己的 <see cref="IUpdateApplyGate" /> 時不覆蓋。解析閘門時需要已註冊 <see cref="IBusyCoordinator" />
    /// （例如先呼叫 <c>AddDesktopKitBusyCoordinator</c>），否則解析會擲出 <see cref="InvalidOperationException" />。
    /// </remarks>
    /// <param name="services">服務集合。</param>
    /// <param name="configure">調整原因文字的委派。</param>
    /// <returns>服務集合。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services" /> 為 <see langword="null" />。</exception>
    public static IServiceCollection AddDesktopKitBusyUpdateApplyGate(
        this IServiceCollection services,
        Action<BusyCoordinatorUpdateApplyGateOptions>? configure = null
    ) {
        ArgumentNullException.ThrowIfNull(services);

        BusyCoordinatorUpdateApplyGateOptions options = new();
        configure?.Invoke(options);

        // 預設閘門以 TryAdd 佔位，必須先移除才能讓本方法與 AddDesktopKitUpdates 的呼叫順序無關；App 自己的閘門不移除。
        ServiceDescriptor? defaultGate = services.FirstOrDefault(descriptor =>
            descriptor.ServiceType == typeof(IUpdateApplyGate)
            && !descriptor.IsKeyedService
            && descriptor.ImplementationType == typeof(AllowAllUpdateApplyGate)
        );
        if (defaultGate is not null) {
            services.Remove(defaultGate);
        }

        services.TryAddSingleton(options);
        services.TryAddSingleton<IUpdateApplyGate>(provider => new BusyCoordinatorUpdateApplyGate(
            provider.GetRequiredService<IBusyCoordinator>(),
            provider.GetRequiredService<BusyCoordinatorUpdateApplyGateOptions>(),
            provider.GetService<ILogger<BusyCoordinatorUpdateApplyGate>>()
        ));

        return services;
    }
}
