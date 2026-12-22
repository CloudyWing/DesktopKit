using System.Globalization;
using CloudyWing.DesktopKit.Updates;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.Updates.MudBlazor;

/// <summary>
/// 放在 AppBar 的更新提示，預設只在新版本下載完成後出現，<see cref="ShowWhenAvailable" /> 啟用時找到新版本即出現，點擊後導覽到指定頁面。
/// </summary>
public partial class UpdateReadyIndicator : ComponentBase, IDisposable {
    /// <summary>
    /// 取得或設定點擊提示後導覽的位址。
    /// </summary>
    [Parameter, EditorRequired]
    public string Href { get; set; } = "";

    /// <summary>
    /// 取得或設定一個值，用以指出找到新版本但尚未下載時是否也顯示提示。下載中等其他階段不顯示。
    /// </summary>
    /// <value>預設為 <see langword="false" />，只在下載完成可套用時顯示。</value>
    [Parameter]
    public bool ShowWhenAvailable { get; set; }

    /// <summary>
    /// 取得或設定尚未下載時提示文字的格式，<c>{0}</c> 代入新版本；版本空白時顯示內建文字。
    /// 只在 <see cref="ShowWhenAvailable" /> 啟用時使用。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? AvailableLabelFormat { get; set; }

    /// <summary>
    /// 取得或設定下載完成可套用時提示文字的格式，<c>{0}</c> 代入新版本；版本空白時顯示內建文字。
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

    private string AvailableLabelFormatText => AvailableLabelFormat ?? UpdateTexts.AvailableIndicatorLabelFormat;

    private bool IsVisible => UpdateService.State.Phase == UpdatePhase.Ready
        || (ShowWhenAvailable && UpdateService.State.Phase == UpdatePhase.Available);

    private string LabelText => UpdateService.State.Phase == UpdatePhase.Available
        ? UpdateTexts.FormatVersioned(
            AvailableLabelFormatText,
            UpdateService.State.AvailableVersion,
            UpdateTexts.AvailableIndicatorLabelFallback
        )
        : UpdateTexts.FormatVersioned(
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
