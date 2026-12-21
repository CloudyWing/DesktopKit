using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 註冊更新功能的 <see cref="IServiceCollection" /> 擴充方法。
/// </summary>
public static class UpdateServiceCollectionExtensions {
    // 例外訊息維持中文，不隨 UI 語系變動。
    private const string InvalidSourceExceptionMessage = "更新來源必須是 HTTPS 網址，且不可包含帳號密碼。";

    // System.Threading.Timer 的間隔上限是 uint.MaxValue - 1 毫秒，CancellationTokenSource 的逾時上限是 int.MaxValue 毫秒。
    private static readonly TimeSpan MaxPeriodicCheckInterval = TimeSpan.FromMilliseconds(uint.MaxValue - 1d);
    private static readonly TimeSpan MaxApplyGateTimeout = TimeSpan.FromMilliseconds(int.MaxValue);

    /// <summary>
    /// 註冊更新服務與預設實作。<see cref="IUpdateEngine" />、<see cref="IUpdateFeedProvider" />、
    /// <see cref="IUpdatePreferenceStore" />、<see cref="IUpdateApplyGate" /> 與 <see cref="TimeProvider" />
    /// 以 TryAdd 註冊，App 先註冊者優先；<see cref="IUpdateApplyHook" /> 沒有預設實作，依註冊順序執行。
    /// </summary>
    /// <param name="services">服務集合。</param>
    /// <param name="gitHubRepositoryUrl">GitHub 儲存庫網址，必須是不含帳號密碼的絕對 HTTPS 網址。</param>
    /// <param name="configure">選用的選項設定。</param>
    /// <returns>服務集合。</returns>
    /// <exception cref="ArgumentException">網址不合規，間隔與逾時不為正值或超過計時器允許的上限，或預設下載方式不是已定義的值。</exception>
    public static IServiceCollection AddDesktopKitUpdates(
        this IServiceCollection services,
        string gitHubRepositoryUrl,
        Action<DesktopKitUpdateOptions>? configure = null
    ) {
        ArgumentNullException.ThrowIfNull(services);

        if (!UpdateSourceResolver.Resolve(gitHubRepositoryUrl, null).IsValid) {
            throw new ArgumentException(InvalidSourceExceptionMessage, nameof(gitHubRepositoryUrl));
        }

        DesktopKitUpdateOptions options = new();
        configure?.Invoke(options);

        if (options.PeriodicCheckInterval <= TimeSpan.Zero || options.PeriodicCheckInterval > MaxPeriodicCheckInterval) {
            throw new ArgumentException(
                $"PeriodicCheckInterval must be greater than zero and not exceed {MaxPeriodicCheckInterval}.",
                nameof(configure)
            );
        }

        if (options.ApplyGateTimeout <= TimeSpan.Zero || options.ApplyGateTimeout > MaxApplyGateTimeout) {
            throw new ArgumentException(
                $"ApplyGateTimeout must be greater than zero and not exceed {MaxApplyGateTimeout}.",
                nameof(configure)
            );
        }

        if (!Enum.IsDefined(options.DefaultDownloadMode)) {
            throw new ArgumentException(
                $"DefaultDownloadMode must be a defined {nameof(UpdateDownloadMode)} value.",
                nameof(configure)
            );
        }

        services.AddSingleton(options);
        services.AddSingleton(new UpdateConfiguration(gitHubRepositoryUrl, options));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IUpdateEngine, VelopackUpdateEngine>();
        services.TryAddSingleton<IUpdateFeedProvider, NullUpdateFeedProvider>();
        services.TryAddSingleton<IUpdatePreferenceStore, InMemoryUpdatePreferenceStore>();
        services.TryAddSingleton<IUpdateApplyGate, AllowAllUpdateApplyGate>();
        services.TryAddSingleton<IUpdateService, UpdateService>();

        return services;
    }
}
