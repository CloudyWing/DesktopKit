using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 套用共用調色盤與主題模式偏好的主題提供者，需放在其他 MudBlazor 元件的外層。
/// </summary>
public partial class DesktopKitThemeProvider : ComponentBase, IDisposable {
    private MudThemeProvider? themeProvider;
    private MudTheme? resolvedTheme;
    private bool isDarkMode;
    private bool isSystemDarkMode;

    /// <summary>
    /// 取得或設定自訂主題。未指定時使用 <see cref="DesktopKitTheme.Create" /> 並套用 <see cref="SecondaryLight" />、
    /// <see cref="SecondaryDark" />、<see cref="PrimaryLight" />、<see cref="PrimaryDark" /> 與
    /// <see cref="UseTraditionalChineseFonts" />；指定後這四個色彩參數與字型旗標都會被忽略，不會修改傳入的主題。
    /// </summary>
    [Parameter]
    public MudTheme? Theme { get; set; }

    /// <summary>
    /// 取得或設定淺色模式的 Secondary 色彩。
    /// </summary>
    [Parameter]
    public string? SecondaryLight { get; set; }

    /// <summary>
    /// 取得或設定深色模式的 Secondary 色彩。
    /// </summary>
    [Parameter]
    public string? SecondaryDark { get; set; }

    /// <summary>
    /// 取得或設定淺色模式的主色，未指定時使用 <see cref="DesktopKitTheme.PrimaryLight" />。
    /// </summary>
    [Parameter]
    public string? PrimaryLight { get; set; }

    /// <summary>
    /// 取得或設定深色模式的主色，未指定時使用 <see cref="DesktopKitTheme.PrimaryDark" />。
    /// </summary>
    [Parameter]
    public string? PrimaryDark { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出是否在所有字級的字型家族加入 Roboto 與微軟正黑體 UI。預設為 <see langword="false" />，
    /// 字型維持 MudBlazor 預設值；套件不載入字型檔，Roboto 只在系統已安裝時生效。指定 <see cref="Theme" /> 時此旗標被忽略。
    /// </summary>
    [Parameter]
    public bool UseTraditionalChineseFonts { get; set; }

    /// <summary>
    /// 取得或設定要套用主題的內容。
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    public void Dispose() {
        ThemeService.Changed -= OnThemeChanged;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        ThemeService.Changed += OnThemeChanged;
        ApplyThemeMode();
    }

    /// <inheritdoc />
    protected override void OnParametersSet() {
        resolvedTheme = Theme ?? DesktopKitTheme.Create(new DesktopKitThemeOptions {
            SecondaryLight = SecondaryLight,
            SecondaryDark = SecondaryDark,
            PrimaryLight = PrimaryLight,
            PrimaryDark = PrimaryDark,
            UseTraditionalChineseFonts = UseTraditionalChineseFonts
        });
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender) {
        if (!firstRender || themeProvider is null) {
            return;
        }

        // 取得並監看系統的淺色與深色設定，「跟隨系統」時即時切換。
        isSystemDarkMode = await themeProvider.GetSystemDarkModeAsync();
        await themeProvider.WatchSystemDarkModeAsync(OnSystemDarkModeChangedAsync);
        if (ApplyThemeMode()) {
            StateHasChanged();
        }
    }

    private Task OnSystemDarkModeChangedAsync(bool isDark) {
        isSystemDarkMode = isDark;
        return ApplyThemeMode() ? InvokeAsync(StateHasChanged) : Task.CompletedTask;
    }

    private void OnThemeChanged() {
        if (ApplyThemeMode()) {
            _ = InvokeAsync(StateHasChanged);
        }
    }

    // 回傳深色模式是否改變，讓呼叫端只在需要時重新繪製。
    private bool ApplyThemeMode() {
        bool next = ThemeService.Mode switch {
            ThemeMode.Light => false,
            ThemeMode.Dark => true,
            _ => isSystemDarkMode
        };

        if (next == isDarkMode) {
            return false;
        }

        isDarkMode = next;
        return true;
    }
}
