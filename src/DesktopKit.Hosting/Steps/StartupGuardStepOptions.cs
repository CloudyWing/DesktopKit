using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 啟動失敗與逾時處理步驟的選項。入口把建立服務容器至顯示主視窗的步驟包在守衛內。
/// </summary>
public sealed class StartupGuardStepOptions : DesktopAppStepOptions<StartupGuardOptions> {
    /// <summary>
    /// 取得或設定取代預設守衛的委派，參數為要包住的啟動委派與已調整的選項，回傳 <see langword="false" /> 時入口停止啟動。
    /// </summary>
    public Func<Func<CancellationToken, Task>, StartupGuardOptions, Task<bool>>? Replacement { get; set; }
}
