using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 把系統與 WebView2 事件對應到 <see cref="RecoveryTriggers" /> 旗標，與事件實際觸發分離，供單元測試驗證。
/// </summary>
internal static class RecoveryTriggerMap {
    internal static RecoveryTriggers FromSessionSwitch(SessionSwitchReason reason) {
        return reason switch {
            SessionSwitchReason.SessionUnlock => RecoveryTriggers.SessionUnlock,
            SessionSwitchReason.RemoteConnect => RecoveryTriggers.SessionRemoteConnect,
            SessionSwitchReason.ConsoleConnect => RecoveryTriggers.SessionConsoleConnect,
            _ => RecoveryTriggers.None
        };
    }

    internal static RecoveryTriggers FromPowerMode(PowerModes mode) {
        return mode == PowerModes.Resume ? RecoveryTriggers.PowerResume : RecoveryTriggers.None;
    }

    // GPU 程序結束時 WebView2 會自行重啟，只記錄不重建，因此不對應任何旗標。
    internal static RecoveryTriggers FromProcessFailed(CoreWebView2ProcessFailedKind kind) {
        return kind switch {
            CoreWebView2ProcessFailedKind.RenderProcessExited => RecoveryTriggers.RenderProcessFailed,
            CoreWebView2ProcessFailedKind.RenderProcessUnresponsive => RecoveryTriggers.RenderProcessFailed,
            CoreWebView2ProcessFailedKind.BrowserProcessExited => RecoveryTriggers.BrowserProcessExited,
            _ => RecoveryTriggers.None
        };
    }

    // 視窗還原是使用者可見的動作，舊畫面不該再停留一個防抖時間，因此略過防抖。其餘觸發為系統事件，維持防抖合併。
    internal static bool SkipsDebounce(RecoveryTriggers flag) {
        return flag == RecoveryTriggers.WindowRestoredFromHidden;
    }

    internal static bool IsEnabled(RecoveryTriggers configured, RecoveryTriggers flag) {
        return flag != RecoveryTriggers.None && (configured & flag) == flag;
    }
}
