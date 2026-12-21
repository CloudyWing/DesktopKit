using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 單一執行個體步驟的選項。入口預設以 <see cref="DesktopAppOptions.AppId" /> 與 <see cref="DesktopAppOptions.DisplayName" /> 建立協調者。
/// </summary>
/// <remarks>
/// 設有 <see cref="DesktopAppStepOptions{TOptions}.Configure" /> 時，入口建立時不檢查 AppId 的字元；Configure 套用後的 AppId
/// 含不允許的字元，會在啟動時擲出 <see cref="ArgumentException" /> 而使處理序結束，說明見 <see cref="DesktopAppOptions.AppId" />。
/// </remarks>
public sealed class SingleInstanceStepOptions : DesktopAppStepOptions<SingleInstanceOptions> {
    /// <summary>
    /// 取得或設定取代預設協商的委派，回傳 <see langword="false" /> 時入口停止啟動。取代後 <see cref="DesktopApp.SingleInstance" /> 為 <see langword="null" />，入口不訂閱啟用要求。
    /// </summary>
    public Func<SingleInstanceOptions, bool>? Replacement { get; set; }
}
