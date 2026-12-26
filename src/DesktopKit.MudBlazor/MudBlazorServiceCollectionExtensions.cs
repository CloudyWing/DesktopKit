using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 註冊 DesktopKit 主題功能的 <see cref="IServiceCollection" /> 擴充方法。
/// </summary>
public static class MudBlazorServiceCollectionExtensions {
    /// <summary>
    /// 註冊 <see cref="ThemeService" /> 與畫面內通知、確認對話框的核心服務
    /// （<see cref="IPromptService" /> 與 <see cref="IPromptPresenterRegistry" />，見 <see cref="PromptBridge" />）。
    /// <see cref="IThemePreferenceStore" /> 以 TryAdd 註冊記憶體實作，App 先註冊者優先。
    /// 不會註冊 MudBlazor 本身的服務，App 仍需呼叫 <c>AddMudServices</c>。
    /// </summary>
    /// <param name="services">服務集合。</param>
    /// <returns>服務集合。</returns>
    public static IServiceCollection AddDesktopKitMudBlazor(this IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IThemePreferenceStore, InMemoryThemePreferenceStore>();
        services.TryAddSingleton<ThemeService>();
        services.AddDesktopKitPrompts();
        services.AddDesktopKitFileDrop();
        return services;
    }
}
