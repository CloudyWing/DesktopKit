using System.Globalization;
using CloudyWing.DesktopKit.Updates;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.Updates.MudBlazor;

/// <summary>
/// 放在 AppBar 的「可套用」更新提示，只在新版本下載完成後出現，點擊後導覽到指定頁面。
/// </summary>
public partial class UpdateReadyIndicator : ComponentBase, IDisposable {
    /// <summary>
    /// 取得或設定點擊提示後導覽的位址。
    /// </summary>
    [Parameter, EditorRequired]
    public string Href { get; set; } = "";

    /// <summary>
    /// 取得或設定提示文字的格式，<c>{0}</c> 代入新版本；版本空白時顯示內建文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? LabelFormat { get; set; }

    /// <summary>
    /// 取得或設定可存取名稱與提示文字的格式，<c>{0}</c> 代入提示文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? AriaLabelFormat { get; set; }

    private string LabelFormatText => LabelFormat ?? UpdateTexts.ReadyIndicatorLabelFormat;

    private string AriaLabelFormatText => AriaLabelFormat ?? UpdateTexts.ReadyIndicatorAriaLabelFormat;

    private string LabelText => UpdateTexts.FormatVersioned(
        LabelFormatText,
        UpdateService.State.AvailableVersion,
        UpdateTexts.ReadyIndicatorLabelFallback
    );

    private string AriaLabelText => string.Format(CultureInfo.CurrentCulture, AriaLabelFormatText, LabelText);

    /// <inheritdoc />
    public void Dispose() {
        UpdateService.StateChanged -= OnServiceChanged;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        UpdateService.StateChanged += OnServiceChanged;
    }

    private void Navigate() {
        Navigation.NavigateTo(Href);
    }

    private void OnServiceChanged(object? sender, EventArgs e) {
        _ = InvokeAsync(StateHasChanged);
    }
}
