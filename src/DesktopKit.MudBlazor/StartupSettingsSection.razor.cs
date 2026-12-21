using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 設定頁的「開機自動啟動」區塊，含啟動開關與「啟動時最小化」勾選框。
/// 區塊只負責畫面，不含儲存按鈕；變更以 <see cref="EnabledChanged" />、<see cref="StartMinimizedChanged" /> 通知 App，
/// 註冊狀態、保存時機與失敗訊息由 App 決定，並以 <see cref="Enabled" />、<see cref="Disabled" />、<see cref="WarningText" />、
/// <see cref="Saving" />、<see cref="ErrorText" /> 傳回。
/// </summary>
public partial class StartupSettingsSection : ComponentBase {
    /// <summary>
    /// 取得或設定開機自動啟動是否已啟用。
    /// </summary>
    [Parameter]
    public bool Enabled { get; set; }

    /// <summary>
    /// 取得或設定啟動開關變更時的回呼，參數為新的開關狀態。
    /// </summary>
    [Parameter]
    public EventCallback<bool> EnabledChanged { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出是否顯示「啟動時最小化」勾選框。
    /// </summary>
    [Parameter]
    public bool ShowStartMinimized { get; set; } = true;

    /// <summary>
    /// 取得或設定「啟動時最小化」是否已勾選。
    /// </summary>
    [Parameter]
    public bool StartMinimized { get; set; }

    /// <summary>
    /// 取得或設定「啟動時最小化」變更時的回呼，參數為新的勾選狀態。
    /// </summary>
    [Parameter]
    public EventCallback<bool> StartMinimizedChanged { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出是否停用開關與勾選框，例如無法判定目前的註冊狀態時。
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// 取得或設定停用的原因；已停用（<see cref="Disabled" /> 為 <see langword="true" />，或 <see cref="DisabledBy" /> 有值）且不為空白時顯示在區塊內。
    /// </summary>
    /// <value>
    /// 不為空白時優先於 <see cref="DisabledBy" /> 的內建文字，由 App 自行提供並負責本地化。
    /// </value>
    [Parameter]
    public string? DisabledReason { get; set; }

    /// <summary>
    /// 取得或設定開機自動啟動無法在區塊內變更時的控制來源。
    /// </summary>
    /// <value>
    /// 有值時區塊停用開關與勾選框，並在 <see cref="DisabledReason" /> 為空白時，依當時的 UI 語系顯示對應的內建說明文字，
    /// 不需要 App 自行撰寫與切換語系；為 <see langword="null" /> 時不顯示內建說明。
    /// </value>
    [Parameter]
    public StartupDisabledBy? DisabledBy { get; set; }

    /// <summary>
    /// 取得或設定需要使用者注意的警告，例如既有的啟動項目指向不同的程式；空白時不顯示。
    /// </summary>
    [Parameter]
    public string? WarningText { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出 App 是否正在保存設定；保存中會顯示進度並停用開關與勾選框。
    /// </summary>
    [Parameter]
    public bool Saving { get; set; }

    /// <summary>
    /// 取得或設定保存失敗等錯誤訊息；空白時不顯示。
    /// </summary>
    [Parameter]
    public string? ErrorText { get; set; }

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
    /// 取得或設定啟動開關的標籤。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? EnabledLabel { get; set; }

    /// <summary>
    /// 取得或設定「啟動時最小化」勾選框的標籤。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? StartMinimizedLabel { get; set; }

    /// <summary>
    /// 取得或設定開關未啟用時顯示在勾選框旁的提示。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? StartMinimizedDisabledHint { get; set; }

    private bool IsDisabled => Disabled || DisabledBy is not null;

    private string? DisabledReasonText {
        get {
            if (!IsDisabled) {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(DisabledReason)) {
                return DisabledReason;
            }

            return DisabledBy switch {
                StartupDisabledBy.User => SettingsTexts.StartupDisabledByUser,
                StartupDisabledBy.Policy => SettingsTexts.StartupDisabledByPolicy,
                _ => null
            };
        }
    }

    private string TitleText => Title ?? SettingsTexts.StartupTitle;

    private string DescriptionText => Description ?? SettingsTexts.StartupDescription;

    private string EnabledLabelText => EnabledLabel ?? SettingsTexts.StartupEnabledLabel;

    private string StartMinimizedLabelText => StartMinimizedLabel ?? SettingsTexts.StartupStartMinimizedLabel;

    private string StartMinimizedDisabledHintText => StartMinimizedDisabledHint ?? SettingsTexts.StartupStartMinimizedDisabledHint;

    private Task OnEnabledChangedAsync(bool value) {
        return EnabledChanged.InvokeAsync(value);
    }

    private Task OnStartMinimizedChangedAsync(bool value) {
        return StartMinimizedChanged.InvokeAsync(value);
    }
}
