using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 依套件身分建立開機自動啟動的註冊。
/// </summary>
public static class StartupRegistrations {
    /// <summary>
    /// 有套件身分時建立 StartupTask 註冊，否則建立 Run 登錄機碼註冊。
    /// </summary>
    /// <param name="packageIdentity">套件身分。</param>
    /// <param name="options">選項；StartupTask 只使用 <see cref="StartupRegistrationOptions.StartupTaskId" />。</param>
    /// <param name="loggerFactory">記錄器工廠；未傳入時不記錄。</param>
    /// <returns>開機自動啟動註冊。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="packageIdentity" /> 或 <paramref name="options" /> 為 <see langword="null" />。</exception>
    public static IStartupRegistration Create(
        IPackageIdentity packageIdentity,
        StartupRegistrationOptions options,
        ILoggerFactory? loggerFactory = null
    ) {
        ArgumentNullException.ThrowIfNull(packageIdentity);
        ArgumentNullException.ThrowIfNull(options);

        return packageIdentity.HasIdentity
            ? new StartupTaskRegistration(options.StartupTaskId, loggerFactory?.CreateLogger<StartupTaskRegistration>())
            : new StartupRegistration(options, loggerFactory?.CreateLogger<StartupRegistration>());
    }
}
