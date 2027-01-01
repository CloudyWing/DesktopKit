using System.Windows;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Hosting;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Wpf;
using DesktopKitApp.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace DesktopKitApp;

public partial class App : Application {
    private AppPreferences? preferences;

    public App() {
        DesktopAppOptions options = new() {
            AppId = "DesktopKitApp",
            DisplayName = "DESKTOPKIT_DISPLAY_NAME",
            RootComponentType = typeof(Components.Routes.App),
            ConfigureHost = ConfigureServices,
            OnMainWindowCreated = LoadPreferencesAsync,
            // 隱藏到系統匣啟動時介面不繪製，由入口啟動更新服務才會自動檢查。
            StartUpdateServiceOnStartup = true
        };

        // 關閉視窗時依設定頁的選擇結束程式，或縮到系統匣繼續執行。
        options.MainWindow.CloseController.Configure = (closeOptions, _) => {
            closeOptions.BehaviorProvider = () => preferences?.CloseBehavior ?? CloseBehavior.Exit;
        };

        // MSIX 版的 StartupTask 不能帶命令列參數，開機啟動時是否最小化依設定頁保存的偏好。
        options.InitialPresentation.Configure = (presentation, _) => {
            presentation.StartMinimizedOnStartupTask = preferences?.StartMinimized ?? false;
        };

        // 與 StartupRegistrationOptions.ValueName 相同；Velopack 解除安裝前移除指向本程式的開機啟動值。
        options.Velopack.StartupRegistrationValueName = options.AppId;

        DesktopApp.Attach(this, options);
    }

    private void ConfigureServices(HostApplicationBuilder builder, DesktopApp _) {
        IServiceCollection services = builder.Services;
        services.AddMudServices();
        services.AddSingleton<IThemePreferenceStore, FileThemePreferenceStore>();
        services.AddDesktopKitMudBlazor();
        services.AddDesktopKitBusyCoordinator();
        services.AddDesktopKitWpfSystemServices();
        services.AddSingleton<IUpdatePreferenceStore, FileUpdatePreferenceStore>();
        services.AddDesktopKitUpdates("DESKTOPKIT_UPDATE_URL");
        // 登記到 IBusyCoordinator 的作業進行中時，不能套用更新並重新啟動；沒有登記的作業不受保護。
        services.AddDesktopKitBusyUpdateApplyGate();
        services.AddSingleton<AppPreferences>();
    }

    private async Task LoadPreferencesAsync(DesktopApp desktop, CancellationToken cancellationToken) {
        preferences = desktop.Services.GetRequiredService<AppPreferences>();
        await preferences.LoadAsync(cancellationToken);
    }
}
