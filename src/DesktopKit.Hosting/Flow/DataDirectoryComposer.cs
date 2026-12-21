using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 計算 App 的使用者資料目錄選項，供入口的建構階段與 Generic Host 共用同一組計算。
/// </summary>
internal static class DataDirectoryComposer {
    // 依序為：套件身分的實際落點、App 的設定、環境變數導向；後者可覆寫前者。
    internal static Action<UserDataDirectoryOptions> CreateConfigure(
        DesktopAppOptions options,
        IPackageIdentity packageIdentity,
        TestSupportEnvironment environment
    ) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(packageIdentity);
        ArgumentNullException.ThrowIfNull(environment);

        return directoryOptions => {
            if (packageIdentity.HasIdentity && packageIdentity.LocalApplicationDataPath is { } localRoot) {
                directoryOptions.LocalApplicationDataRoot = localRoot;
            }

            options.ConfigureDataDirectory?.Invoke(directoryOptions);
            if (environment.UserDataDirectory is not null) {
                directoryOptions.RootOverride = environment.UserDataDirectory;
            }
        };
    }
}
