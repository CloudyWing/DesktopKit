using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 設定頁的「關閉視窗時」區塊，以單選群組呈現 App 提供的選項。
/// 區塊只負責畫面，不含儲存按鈕；選擇變更時以 <see cref="ValueChanged" /> 通知 App，
/// 保存時機與失敗訊息由 App 決定，並以 <see cref="Saving" />、<see cref="ErrorText" /> 傳回。
/// </summary>
/// <typeparam name="TValue">選項值的型別，例如 App 自己的關閉行為列舉。</typeparam>
public partial class CloseBehaviorSettingsSection<TValue> : ComponentBase {
    /// <summary>
    /// 取得或設定可選擇的選項，依清單順序顯示。
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<SettingOption<TValue>>? Options { get; set; }

    /// <summary>
    /// 取得或設定目前選取的值。
    /// </summary>
    [Parameter]
    public TValue? Value { get; set; }

    /// <summary>
    /// 取得或設定選擇變更時的回呼，參數為新選取的值。
    /// </summary>
    [Parameter]
    public EventCallback<TValue> ValueChanged { get; set; }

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
    /// 取得或設定單選群組的名稱，同時是螢幕閱讀器朗讀的群組標題。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? Legend { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出是否停用整組選項。
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出 App 是否正在保存設定；保存中會顯示進度並停用整組選項。
    /// </summary>
    [Parameter]
    public bool Saving { get; set; }

    /// <summary>
    /// 取得或設定保存失敗等錯誤訊息；空白時不顯示。
    /// </summary>
    [Parameter]
    public string? ErrorText { get; set; }

    private string TitleText => Title ?? SettingsTexts.CloseBehaviorTitle;

    private string DescriptionText => Description ?? SettingsTexts.CloseBehaviorDescription;

    private string LegendText => Legend ?? SettingsTexts.CloseBehaviorLegend;

    /// <inheritdoc />
    protected override void OnParametersSet() {
        ArgumentNullException.ThrowIfNull(Options);
    }

    private Task OnValueChangedAsync(TValue? value) {
        return value is null ? Task.CompletedTask : ValueChanged.InvokeAsync(value);
    }
}
