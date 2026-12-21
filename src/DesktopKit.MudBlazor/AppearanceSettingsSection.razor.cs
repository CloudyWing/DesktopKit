using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 設定頁的「外觀」區塊，以卡片包住 <see cref="ThemeModeSelector" />，可單獨放在設定頁的任何位置。
/// </summary>
public partial class AppearanceSettingsSection : ComponentBase {
    /// <summary>
    /// 取得或設定區塊標題。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>
    /// 取得或設定區塊說明。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>
    /// 取得或設定三格切換的標籤，同時是切換群組的可存取性名稱。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? Label { get; set; }

    private string TitleText => Title ?? ThemeTexts.AppearanceTitle;

    private string DescriptionText => Description ?? ThemeTexts.AppearanceDescription;

    private string LabelText => Label ?? ThemeTexts.DefaultLabel;
}
