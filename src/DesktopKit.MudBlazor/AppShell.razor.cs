using System.Reflection;
using CloudyWing.DesktopKit.Core;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 組合 Popover、Dialog、Snackbar 提供者、確認對話框橋接元件與 <c>Router</c> 的 App 外殼。
/// </summary>
/// <remarks>
/// 外殼需要 <c>AddMudServices</c> 與 <c>AddDesktopKitMudBlazor</c> 的註冊，並放在 <see cref="DesktopKitThemeProvider" /> 內，
/// 彈出層才會套用主題色。外殼不含 <c>HeadOutlet</c>（由 App 在根元件自行放置）、
/// <see cref="DesktopKitThemeProvider" /> 與 <see cref="PageErrorBoundary" />（應包在 layout 的 <c>@Body</c> 外）。
/// 已註冊 <see cref="IUICultureService" /> 時，語言切換會重建 <c>Router</c> 的整個子樹，頁面元件內未保存的狀態（輸入與捲動位置）隨之重設，
/// 存放在服務內的狀態保留；Popover、Dialog 與 Snackbar 提供者不重建，已開啟的對話框不會關閉。
/// </remarks>
public partial class AppShell : ComponentBase, IDisposable {
    private IUICultureService? cultureService;
    private string cultureKey = "";

    /// <summary>
    /// 取得或設定含有路由頁面的 App 組件。
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Assembly? AppAssembly { get; set; }

    /// <summary>
    /// 取得或設定其他含有路由頁面的組件。
    /// </summary>
    [Parameter]
    public IEnumerable<Assembly>? AdditionalAssemblies { get; set; }

    /// <summary>
    /// 取得或設定預設的 layout 型別；未指定時頁面不套用 layout。
    /// </summary>
    [Parameter]
    public Type? DefaultLayout { get; set; }

    /// <summary>
    /// 取得或設定找不到路由時顯示的內容，會顯示在 <see cref="DefaultLayout" /> 內；未指定時顯示預設的提示文字。
    /// </summary>
    [Parameter]
    public RenderFragment? NotFound { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized() {
        cultureService = Services.GetService(typeof(IUICultureService)) as IUICultureService;
        if (cultureService is not null) {
            cultureKey = cultureService.EffectiveCulture.Name;
            cultureService.CultureChanged += OnCultureChanged;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet() {
        ArgumentNullException.ThrowIfNull(AppAssembly);
    }

    /// <inheritdoc />
    public void Dispose() {
        if (cultureService is not null) {
            cultureService.CultureChanged -= OnCultureChanged;
        }
    }

    private void OnCultureChanged(object? sender, EventArgs e) {
        _ = InvokeAsync(() => {
            cultureKey = cultureService!.EffectiveCulture.Name;
            StateHasChanged();
        });
    }
}
