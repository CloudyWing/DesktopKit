using System.Diagnostics;
using CloudyWing.DesktopKit.Wpf;
using Velopack;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 產生 Velopack 解除安裝前的掛鉤，移除 <see cref="StartupRegistration" /> 寫入的開機啟動值。
/// </summary>
/// <remarks>
/// 掛鉤執行時沒有 Generic Host 與記錄器，失敗以 <see cref="Trace" /> 記錄。掛鉤攔截全部例外，
/// 不中斷之後 App 在 <see cref="VelopackStepOptions.Configure" /> 掛上的掛鉤與解除安裝流程。
/// </remarks>
internal static class VelopackUninstallHook {
    internal static VelopackHook Create(string valueName) {
        return Create(() => new StartupRegistration(new StartupRegistrationOptions { ValueName = valueName }).TryDisableIfMatchesExecutable());
    }

    internal static VelopackHook Create(Func<bool> removeStartupValue) {
        return _ => {
            try {
                if (!removeStartupValue()) {
                    Trace.TraceWarning("解除安裝時無法移除開機自動啟動的登錄值。");
                }
            } catch (Exception exception) {
                Trace.TraceWarning($"解除安裝時移除開機自動啟動的登錄值失敗：{exception.Message}");
            }
        };
    }
}
