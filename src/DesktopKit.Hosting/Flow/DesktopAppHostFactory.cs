using System.Reflection;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 建立桌面 App 使用的 Generic Host。
/// </summary>
internal static class DesktopAppHostFactory {
    internal static IHost Build(DesktopApp app, TestSupportEnvironment environment) {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(environment);

        DesktopAppOptions options = app.Options;

        // DisableDefaults 使設定來源、記錄提供者與命令列參數解析都不加入；內容根目錄不取目前目錄，
        // 因為開機自動啟動時目前目錄可能是系統目錄。不傳入命令列參數，避免旗標參數被當成鍵值。
        HostApplicationBuilder builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings {
            DisableDefaults = true,
            ContentRootPath = AppContext.BaseDirectory,
            ApplicationName = Assembly.GetEntryAssembly()?.GetName().Name ?? options.AppId
        });

        builder.Services.RemoveAll<IHostLifetime>();
        builder.Services.AddSingleton<IHostLifetime, DesktopHostLifetime>();
        builder.Services.Configure<HostOptions>(hostOptions => {
            hostOptions.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
            hostOptions.ShutdownTimeout = TimeSpan.FromSeconds(5);
        });
        builder.Services.AddSingleton(app);
        builder.Services.TryAddSingleton(app.PackageIdentity);
        if (app.UICultureService is { } uiCultureService) {
            builder.Services.TryAddSingleton<IUICultureService>(uiCultureService);
        }

        string storageAppName = options.EffectiveStorageAppName;
        Action<UserDataDirectoryOptions> configureDirectory = DataDirectoryComposer.CreateConfigure(
            options,
            app.PackageIdentity,
            environment
        );
        builder.Services.AddDesktopKitStorage(storageAppName, configureDirectory);
        builder.Services.AddDesktopKitWpf(options.ConfigureWpf);

        if (environment.StartupMarkerPath is not null) {
            string markerPath = environment.StartupMarkerPath;
            builder.Services.AddSingleton(provider => new StartupMarkerWriter(
                markerPath,
                provider.GetService<ILogger<StartupMarkerWriter>>()
            ));
        }

        options.ConfigureHost?.Invoke(builder, app);

        if (environment.UserDataDirectory is not null) {
            // App 在 ConfigureHost 內自行註冊的 UserDataDirectory 也要被導向。
            builder.Services.RemoveAll<UserDataDirectory>();
            builder.Services.AddSingleton(_ => {
                UserDataDirectoryOptions directoryOptions = new();
                configureDirectory(directoryOptions);
                return new UserDataDirectory(storageAppName, directoryOptions);
            });
        }

        return builder.Build();
    }
}
