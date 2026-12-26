using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 依 <see cref="RecoveryTriggers" /> 訂閱系統事件，並把 WebView2 程序失敗轉為重建觸發。
/// </summary>
/// <remarks>
/// <see cref="SystemEvents" /> 是靜態事件，未取消訂閱會洩漏持有處理常式的物件，因此釋放時必須取消。
/// 事件在 UI 執行緒以外的執行緒觸發，<c>trigger</c> 必須是執行緒安全的。沒有勾選的來源完全不訂閱。
/// <c>trigger</c> 的第二個參數指出這次觸發是否要先判斷需要重建才重建，只有顯示設定變更為 <see langword="true" />。
/// </remarks>
internal sealed partial class WebViewRecoverySources : IDisposable {
    private readonly RecoveryTriggers triggers;
    private readonly Action<string, bool> trigger;
    private readonly ILogger logger;
    private readonly SessionSwitchEventHandler? sessionSwitchHandler;
    private readonly PowerModeChangedEventHandler? powerModeHandler;
    private readonly EventHandler? displaySettingsHandler;
    private int disposed;

    internal WebViewRecoverySources(RecoveryTriggers triggers, Action<string, bool> trigger, ILogger logger) {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(logger);

        this.triggers = triggers;
        this.trigger = trigger;
        this.logger = logger;

        RecoveryTriggers sessionFlags = RecoveryTriggers.SessionUnlock
            | RecoveryTriggers.SessionRemoteConnect
            | RecoveryTriggers.SessionConsoleConnect;
        if ((triggers & sessionFlags) != RecoveryTriggers.None) {
            sessionSwitchHandler = OnSessionSwitch;
            SystemEvents.SessionSwitch += sessionSwitchHandler;
        }

        if (RecoveryTriggerMap.IsEnabled(triggers, RecoveryTriggers.PowerResume)) {
            powerModeHandler = OnPowerModeChanged;
            SystemEvents.PowerModeChanged += powerModeHandler;
        }

        if (RecoveryTriggerMap.IsEnabled(triggers, RecoveryTriggers.DisplaySettingsChanged)) {
            displaySettingsHandler = OnDisplaySettingsChanged;
            SystemEvents.DisplaySettingsChanged += displaySettingsHandler;
        }
    }

    /// <summary>
    /// 處理 WebView2 程序失敗。GPU 程序與其他種類只記錄，不重建，因為 WebView2 會自行重啟 GPU 程序。
    /// </summary>
    internal void HandleProcessFailed(CoreWebView2ProcessFailedKind kind) {
        RecoveryTriggers flag = RecoveryTriggerMap.FromProcessFailed(kind);
        if (flag == RecoveryTriggers.None) {
            LogProcessFailedIgnored(kind.ToString());
            return;
        }

        if (!RecoveryTriggerMap.IsEnabled(triggers, flag)) {
            LogProcessFailedNotEnabled(kind.ToString());
            return;
        }

        trigger("process-failed:" + kind, false);
    }

    public void Dispose() {
        if (Interlocked.Exchange(ref disposed, 1) != 0) {
            return;
        }

        if (sessionSwitchHandler is not null) {
            SystemEvents.SessionSwitch -= sessionSwitchHandler;
        }

        if (powerModeHandler is not null) {
            SystemEvents.PowerModeChanged -= powerModeHandler;
        }

        if (displaySettingsHandler is not null) {
            SystemEvents.DisplaySettingsChanged -= displaySettingsHandler;
        }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e) {
        RecoveryTriggers flag = RecoveryTriggerMap.FromSessionSwitch(e.Reason);
        if (RecoveryTriggerMap.IsEnabled(triggers, flag)) {
            trigger(flag.ToString(), false);
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e) {
        RecoveryTriggers flag = RecoveryTriggerMap.FromPowerMode(e.Mode);
        if (RecoveryTriggerMap.IsEnabled(triggers, flag)) {
            trigger(flag.ToString(), false);
        }
    }

    internal void OnDisplaySettingsChanged(object? sender, EventArgs e) {
        trigger(RecoveryTriggers.DisplaySettingsChanged.ToString(), true);
    }

    [LoggerMessage(EventId = 4161, Level = LogLevel.Information, Message = "WebView2 程序失敗（{Kind}），不重建。")]
    private partial void LogProcessFailedIgnored(string kind);

    [LoggerMessage(EventId = 4162, Level = LogLevel.Information, Message = "WebView2 程序失敗（{Kind}），但未啟用對應的重建觸發。")]
    private partial void LogProcessFailedNotEnabled(string kind);
}
