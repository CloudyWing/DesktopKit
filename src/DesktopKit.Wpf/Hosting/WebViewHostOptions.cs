using System.IO;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="BlazorWebViewHost" /> 的選項。
/// </summary>
public sealed class WebViewHostOptions {
    /// <summary>
    /// 取得或設定靜態檔案中的宿主頁面路徑，預設為 <c>wwwroot/index.html</c>。
    /// </summary>
    public string HostPage { get; set; } = "wwwroot/index.html";

    /// <summary>
    /// 取得或設定根元件的型別，必須設定且實作 <see cref="IComponent" />。
    /// </summary>
    public Type? RootComponentType { get; set; }

    /// <summary>
    /// 取得或設定根元件在宿主頁面中的 CSS 選擇器，預設為 <c>#app</c>。
    /// </summary>
    public string RootSelector { get; set; } = "#app";

    /// <summary>
    /// 取得或設定 WebView2 的使用者資料夾。為 <see langword="null" /> 時由 BlazorWebView 決定，位於 <c>%LocalAppData%</c> 下以進入點組件名稱加 <c>.WebView2</c> 命名的資料夾。
    /// </summary>
    public string? UserDataFolder { get; set; }

    /// <summary>
    /// 取得或設定外部連結的處理方式，預設為 <see cref="ExternalLinkMode.OpenInDefaultBrowser" />。
    /// </summary>
    public ExternalLinkMode ExternalLinks { get; set; } = ExternalLinkMode.OpenInDefaultBrowser;

    /// <summary>
    /// 取得或設定允許網頁使用的權限，預設為 <see cref="WebViewPermissions.None" />，所有權限請求一律被拒絕且不顯示提示。
    /// </summary>
    /// <remarks>
    /// 允許清單不分來源網域，適用於 WebView 載入的所有頁面；<see cref="ExternalLinks" /> 設為
    /// <see cref="ExternalLinkMode.OpenInWebView" /> 時，外部頁面也適用。預設的外部連結模式不會把外部頁面載入 WebView。
    /// 決定不會寫入 WebView2 的使用者資料，因此修改允許清單後立即生效。
    /// </remarks>
    public WebViewPermissions AllowedPermissions { get; set; } = WebViewPermissions.None;

    /// <summary>
    /// 取得或設定一個值，用以指出 WebView2 遺失最後一個影格時是否自動補畫，預設為 <see langword="true" />。
    /// </summary>
    /// <remarks>
    /// 每次建立 WebView 時讀取。設為 <see langword="false" /> 時不讀取控制項的內部狀態，也不訂閱相關事件。
    /// </remarks>
    public bool IsFrameRecoveryEnabled { get; set; } = true;

    /// <summary>
    /// 取得 WebView 重建的選項。
    /// </summary>
    public WebViewRecoveryOptions Recovery { get; } = new();

    internal void Validate() {
        ArgumentException.ThrowIfNullOrWhiteSpace(HostPage);
        ArgumentException.ThrowIfNullOrWhiteSpace(RootSelector);

        if (RootComponentType is null) {
            throw new InvalidOperationException("必須設定 RootComponentType。");
        }

        if (!typeof(IComponent).IsAssignableFrom(RootComponentType)) {
            throw new ArgumentException("RootComponentType 必須實作 IComponent。", nameof(RootComponentType));
        }

        if (UserDataFolder is not null
            && (string.IsNullOrWhiteSpace(UserDataFolder) || UserDataFolder.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        ) {
            throw new ArgumentException("UserDataFolder 不可為空白或含路徑不允許的字元。", nameof(UserDataFolder));
        }

        WebViewPermissions definedPermissions = Enum.GetValues<WebViewPermissions>().Aggregate(
            WebViewPermissions.None,
            (combined, flag) => combined | flag
        );
        if ((AllowedPermissions & ~definedPermissions) != WebViewPermissions.None) {
            throw new ArgumentException("AllowedPermissions 含未定義的權限。", nameof(AllowedPermissions));
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(Recovery.DebounceDelay, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Recovery.DebounceDelay, TimerLimits.Max);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(Recovery.BusyRecheckDelay, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Recovery.BusyRecheckDelay, TimerLimits.Max);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(Recovery.ReleaseTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Recovery.ReleaseTimeout, TimerLimits.Max);
    }
}
