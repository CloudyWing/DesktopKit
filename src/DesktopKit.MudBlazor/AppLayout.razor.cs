using System.Globalization;
using global::MudBlazor;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 桌面 App 的版面骨架：頂端列（導覽開關、標題、忙碌指示、更新指示、主題選單）、側邊導覽與主要內容區。
/// 在 App 的 layout 以 <c>&lt;AppLayout ...&gt;@Body&lt;/AppLayout&gt;</c> 使用，不是 <c>LayoutComponentBase</c>。
/// </summary>
/// <remarks>
/// <para>
/// 頂端列右側由左至右依序為 <see cref="AppBarContent" />、忙碌指示、<see cref="UpdateIndicator" /> 與主題選單。
/// 忙碌指示依 <c>IOperationTracker</c> 顯示進行中的作業，導覽項目不因作業進行而停用。
/// </para>
/// <para>
/// 主要內容預設以 <see cref="PageErrorBoundary" /> 包住，頁面發生例外時頂端列與導覽仍可操作，
/// 此時 App 需要已註冊記錄服務（<c>AddLogging</c>）；不需要時可將 <see cref="WrapInErrorBoundary" /> 設為
/// <see langword="false" />。畫面中也需要 <c>MudPopoverProvider</c>（<see cref="AppShell" /> 已提供）。
/// </para>
/// </remarks>
public partial class AppLayout : ComponentBase {
    private bool isDrawerOpen = true;

    /// <summary>
    /// 取得或設定頂端列顯示的 App 名稱。
    /// </summary>
    [Parameter]
    public string Title { get; set; } = "";

    /// <summary>
    /// 取得或設定側邊導覽的項目，依清單順序顯示；<see langword="null" /> 視同沒有項目。
    /// </summary>
    [Parameter]
    public IReadOnlyList<AppNavItem> NavItems { get; set; } = [];

    /// <summary>
    /// 取得或設定放在頂端列右側最前面的內容。
    /// </summary>
    [Parameter]
    public RenderFragment? AppBarContent { get; set; }

    /// <summary>
    /// 取得或設定放在忙碌指示之後、主題選單之前的更新指示內容，例如更新套件的 <c>UpdateReadyIndicator</c>。
    /// </summary>
    [Parameter]
    public RenderFragment? UpdateIndicator { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出是否在頂端列顯示忙碌指示。
    /// </summary>
    [Parameter]
    public bool ShowBusyIndicator { get; set; } = true;

    /// <summary>
    /// 取得或設定一個值，用以指出是否在頂端列顯示主題選單。
    /// </summary>
    [Parameter]
    public bool ShowThemeMenu { get; set; } = true;

    /// <summary>
    /// 取得或設定顯示在導覽底部的版本號（不含開頭的 <c>v</c>）；空白時不輸出頁尾。
    /// </summary>
    [Parameter]
    public string? Version { get; set; }

    /// <summary>
    /// 取得或設定按下版本號時前往的路徑；<see langword="null" /> 時版本號只顯示文字。
    /// </summary>
    [Parameter]
    public string? AboutHref { get; set; }

    /// <summary>
    /// 取得或設定主要內容的最大寬度。
    /// </summary>
    [Parameter]
    public MaxWidth MaxWidth { get; set; } = MaxWidth.Large;

    /// <summary>
    /// 取得或設定一個值，用以指出是否以 <see cref="PageErrorBoundary" /> 包住主要內容。
    /// </summary>
    [Parameter]
    public bool WrapInErrorBoundary { get; set; } = true;

    /// <summary>
    /// 取得或設定主要內容，通常是 layout 的 <c>@Body</c>。
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private IReadOnlyList<AppNavItem> Items => NavItems ?? [];

    private bool HasVersion => !string.IsNullOrWhiteSpace(Version);

    private string VersionText => string.Format(CultureInfo.CurrentCulture, ShellTexts.VersionTextFormat, Version);

    private string VersionLabel => string.Format(CultureInfo.CurrentCulture, ShellTexts.VersionLabelFormat, Version);

    private void ToggleDrawer() {
        isDrawerOpen = !isDrawerOpen;
    }

    private void NavigateToAbout() {
        if (AboutHref is not null) {
            Navigation.NavigateTo(AboutHref);
        }
    }
}
