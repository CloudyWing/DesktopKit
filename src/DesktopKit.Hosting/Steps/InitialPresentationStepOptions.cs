using System.Windows;
using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 初次顯示步驟的選項。入口預設以 <see cref="StartMinimized" /> 呈現主視窗，停用時改為直接顯示。
/// </summary>
public sealed class InitialPresentationStepOptions : DesktopAppStepOptions<StartMinimizedOptions> {
    /// <summary>
    /// 取得或設定取代預設呈現的委派，參數為主視窗、是否要求最小化啟動與系統匣。
    /// </summary>
    public Action<Window, bool, TrayIconService?>? Replacement { get; set; }
}
