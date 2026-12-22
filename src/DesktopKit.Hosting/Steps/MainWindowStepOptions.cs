using System.Windows;
using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 主視窗與宿主步驟的選項，涵蓋預設視窗、WebView 宿主、系統匣、關閉流程與標題列。
/// </summary>
public sealed class MainWindowStepOptions {
    /// <summary>
    /// 取得或設定取代預設視窗的工廠。視窗的 <see cref="System.Windows.Controls.ContentControl.Content" /> 為 <see langword="null" /> 時入口放入
    /// <see cref="System.Windows.Controls.Grid" />，為 <see cref="System.Windows.Controls.Panel" /> 時宿主放入該面板，其他型別擲出 <see cref="InvalidOperationException" />。
    /// </summary>
    public Func<DesktopApp, Window>? Factory { get; set; }

    /// <summary>
    /// 取得或設定預設視窗的標題，為 <see langword="null" /> 時使用 <see cref="DesktopAppOptions.DisplayName" />。只套用於預設視窗。
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// 取得或設定預設視窗的寬度。
    /// </summary>
    /// <value>預設為 1000。</value>
    public double Width { get; set; } = 1000;

    /// <summary>
    /// 取得或設定預設視窗的高度。
    /// </summary>
    /// <value>預設為 720。</value>
    public double Height { get; set; } = 720;

    /// <summary>
    /// 取得或設定預設視窗的最小寬度。
    /// </summary>
    /// <value>預設為 760。</value>
    public double MinWidth { get; set; } = 760;

    /// <summary>
    /// 取得或設定預設視窗的最小高度。
    /// </summary>
    /// <value>預設為 560。</value>
    public double MinHeight { get; set; } = 560;

    /// <summary>
    /// 取得或設定在建立 WebView 宿主前調整 <see cref="WebViewHostOptions" /> 的委派。
    /// </summary>
    public Action<WebViewHostOptions, DesktopApp>? ConfigureWebView { get; set; }

    /// <summary>
    /// 取得系統匣的選項。<see cref="TrayIconOptions.ToolTip" /> 預設為 <see cref="DesktopAppOptions.DisplayName" />。
    /// </summary>
    public TrayStepOptions Tray { get; } = new();

    /// <summary>
    /// 取得關閉流程的選項。<see cref="WindowCloseOptions.BusyCoordinator" /> 預設為服務容器中的忙碌協調器，
    /// <see cref="WindowCloseOptions.NoticeTitle" /> 預設為 <see cref="DesktopAppOptions.DisplayName" />（空白時為 <see cref="DesktopAppOptions.AppId" />）。
    /// </summary>
    public CloseControllerStepOptions CloseController { get; } = new();

    /// <summary>
    /// 取得或設定一個值，用以指出標題列的深淺色是否跟隨主題服務（容器中必須有 <see cref="CloudyWing.DesktopKit.MudBlazor.ThemeService" />）。
    /// </summary>
    /// <value>預設為 <see langword="true" />。</value>
    public bool TitleBarFollowsTheme { get; set; } = true;
}
