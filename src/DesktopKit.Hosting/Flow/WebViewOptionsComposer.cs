using System.IO;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.Extensions.DependencyInjection;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 組合 <see cref="WebViewHostOptions" />：入口預設值、App 的調整、資料目錄導向與啟動完成標記包裝。
/// </summary>
internal static class WebViewOptionsComposer {
    internal static WebViewHostOptions Compose(DesktopApp app, TestSupportEnvironment environment) {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(environment);

        DesktopAppOptions options = app.Options;
        WebViewHostOptions webViewOptions = new() {
            HostPage = options.HostPage,
            RootComponentType = options.RootComponentType
        };
        webViewOptions.Recovery.BusyCoordinator = app.Services.GetService<IBusyCoordinator>();

        options.MainWindow.ConfigureWebView?.Invoke(webViewOptions, app);

        if (environment.UserDataDirectory is not null && webViewOptions.UserDataFolder is null) {
            webViewOptions.UserDataFolder = Path.Combine(environment.UserDataDirectory, "webview2");
        }

        // 具備 MSIX 套件身分時，WebView2 的資料放進使用者資料目錄的 webview2 子資料夾。
        if (app.PackageIdentity.HasIdentity && webViewOptions.UserDataFolder is null) {
            webViewOptions.UserDataFolder = Path.Combine(app.Services.GetRequiredService<UserDataDirectory>().FullPath, "webview2");
        }

        if (environment.StartupMarkerPath is not null && webViewOptions.RootComponentType is not null) {
            webViewOptions.RootComponentType = typeof(StartupMarkerRoot<>).MakeGenericType(webViewOptions.RootComponentType);
        }

        return webViewOptions;
    }
}
