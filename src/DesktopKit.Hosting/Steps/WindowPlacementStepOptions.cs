using System.Windows;
using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 視窗位置還原步驟的選項。入口在第一次顯示之前載入並等待位置。
/// </summary>
public sealed class WindowPlacementStepOptions : DesktopAppStepOptions<WindowPlacementOptions> {
    /// <summary>
    /// 取得或設定取代預設還原的委派，回傳的物件在關閉視窗資源時第一個釋放。
    /// </summary>
    public Func<Window, DesktopApp, CancellationToken, Task<IDisposable?>>? Replacement { get; set; }
}
