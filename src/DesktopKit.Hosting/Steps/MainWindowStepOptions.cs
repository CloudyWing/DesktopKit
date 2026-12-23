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
    /// 取得或設定預設視窗圖示的 pack URI，為 <see langword="null" /> 時維持 WPF 的預設圖示。只套用於預設視窗。
    /// </summary>
    /// <remarks>
    /// 只支援 pack URI 與本機檔案 URI，不支援網路位址。相對 URI 視為應用程式資源，與系統匣圖示的寫法一致。<c>.ico</c> 內的多個尺寸都會保留，由 WPF 依用途挑選。
    /// 載入失敗時記錄警告並以預設圖示繼續啟動。
    /// 系統匣圖示由 <see cref="TrayIconOptions.IconUri" /> 另行指定，兩者互不影響。
    /// </remarks>
    public Uri? IconUri { get; set; }

    /// <summary>
    /// 取得或設定預設視窗第一次顯示時的位置。只套用於預設視窗。
    /// </summary>
    /// <value>預設為 <see cref="WindowStartupLocation.Manual" />，即 WPF 的預設。</value>
    /// <remarks>
    /// <para>
    /// 啟用視窗位置記憶且有可套用的記憶位置時，以記憶的位置為準。
    /// </para>
    /// <para>
    /// 預設視窗沒有設定 <see cref="Window.Owner" />，不應使用 <see cref="WindowStartupLocation.CenterOwner" />；要置中時使用
    /// <see cref="WindowStartupLocation.CenterScreen" />。
    /// 停用視窗位置記憶且最小化啟動到工作列時，<see cref="WindowStartupLocation.CenterScreen" /> 不會置中；
    /// 隱藏到系統匣啟動的視窗在第一次顯示時仍會置中。
    /// </para>
    /// </remarks>
    public WindowStartupLocation StartupLocation { get; set; } = WindowStartupLocation.Manual;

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
