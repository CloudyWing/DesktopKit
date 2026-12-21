using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 放在 AppBar 的主題選單，以圖示按鈕開啟「跟隨系統」「淺色」「深色」三個選項。
/// 與 <see cref="ThemeModeSelector" /> 共用同一個 <see cref="ThemeService" />，兩處的選擇會同步。
/// 需要 <c>AddDesktopKitMudBlazor</c> 的註冊，畫面中也需要 <c>MudPopoverProvider</c>。
/// </summary>
public partial class ThemeModeMenu : ComponentBase, IDisposable {
    private static readonly ThemeMode[] Modes = [ThemeMode.System, ThemeMode.Light, ThemeMode.Dark];

    /// <summary>
    /// 取得或設定啟動按鈕可存取名稱的格式，<c>{0}</c> 代入目前模式的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? LabelFormat { get; set; }

    private string LabelFormatText => LabelFormat ?? ThemeTexts.MenuLabelFormat;

    private string ButtonName => string.Format(CultureInfo.CurrentCulture, LabelFormatText, ThemeTexts.GetModeText(ThemeService.Mode));

    /// <inheritdoc />
    public void Dispose() {
        ThemeService.Changed -= OnThemeChanged;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        ThemeService.Changed += OnThemeChanged;
    }

    private Task OnModeSelectedAsync(ThemeMode mode) {
        return ThemeService.SetModeAsync(mode);
    }

    private void OnThemeChanged() {
        _ = InvokeAsync(StateHasChanged);
    }
}
