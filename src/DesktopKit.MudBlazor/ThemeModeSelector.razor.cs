using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 提供「跟隨系統」「淺色」「深色」三個選項的主題三格切換，選擇後立即套用並由 <see cref="ThemeService" /> 儲存。
/// 需要 <c>AddDesktopKitMudBlazor</c> 的註冊，畫面中也需要 <see cref="DesktopKitThemeProvider" />，沒有它時選擇會被儲存，但畫面不會換色。
/// </summary>
public partial class ThemeModeSelector : ComponentBase, IDisposable {
    private readonly string labelId = $"dk-theme-label-{Guid.NewGuid():N}";

    /// <summary>
    /// 取得或設定切換群組的標籤，同時是切換群組的可存取性名稱。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? Label { get; set; }

    private string LabelText => Label ?? ThemeTexts.DefaultLabel;

    private string LabelId => labelId;

    /// <inheritdoc />
    public void Dispose() {
        ThemeService.Changed -= OnThemeChanged;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        ThemeService.Changed += OnThemeChanged;
    }

    private static string GetIcon(ThemeMode mode) {
        return ThemeTexts.GetModeIcon(mode);
    }

    private Task OnModeChangedAsync(ThemeMode mode) {
        return ThemeService.SetModeAsync(mode);
    }

    private void OnThemeChanged() {
        _ = InvokeAsync(StateHasChanged);
    }
}
