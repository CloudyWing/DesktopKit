using CloudyWing.DesktopKit.Updates;
using global::MudBlazor;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.Updates.MudBlazor;

/// <summary>
/// 顯示目前版本與更新狀態，並提供「自動檢查更新」「更新模式」「檢查更新」「下載」「取消」與「套用並重新啟動」的面板。
/// </summary>
/// <remarks>
/// 狀態文字的版本字串以 <c>{0}</c> 代入，格式內的 <c>v</c> 前綴由格式自行決定；版本空白時改用內建文字。
/// </remarks>
public partial class UpdateSettingsPanel : ComponentBase, IDisposable {
    private volatile UpdateApplyResult? lastApplyResult;
    private volatile bool downloadCancelledByUser;
    private volatile bool isRestarting;
    private volatile UpdateState snapshot = null!;

    /// <summary>
    /// 取得或設定面板標題。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>
    /// 取得或設定標題下方的說明文字。
    /// </summary>
    /// <value>
    /// 為 <see langword="null" /> 時使用語系資源的預設文字；<see cref="ShowDownloadMode" /> 為 <see langword="false" /> 時改用不提及下載方式的預設文字。
    /// </value>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>
    /// 取得或設定「自動檢查更新」開關的標籤。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? AutoCheckLabel { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出是否顯示下載模式選項。
    /// </summary>
    /// <remarks>
    /// 為 <see langword="false" /> 時不顯示下載模式選項。此設定只影響顯示，不改變生效的模式；
    /// 生效的模式仍是已保存的偏好，沒有保存時才是 <see cref="DesktopKitUpdateOptions.DefaultDownloadMode" />。
    /// 隱藏時也不顯示手動下載模式的內建提示，<see cref="ManualModeHint" /> 指定的文字照常顯示；
    /// <see cref="Description" /> 未指定時改用不提及下載方式的預設說明。
    /// </remarks>
    /// <value>預設為 <see langword="true" />。</value>
    [Parameter]
    public bool ShowDownloadMode { get; set; } = true;

    /// <summary>
    /// 取得或設定更新模式選項群組的標題。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? ModeLegend { get; set; }

    /// <summary>
    /// 取得或設定「自動背景下載」選項的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? AutomaticModeText { get; set; }

    /// <summary>
    /// 取得或設定「由我按下才下載」選項的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? ManualModeText { get; set; }

    /// <summary>
    /// 取得或設定「檢查更新」按鈕的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? CheckButtonText { get; set; }

    /// <summary>
    /// 取得或設定「下載」按鈕的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? DownloadButtonText { get; set; }

    /// <summary>
    /// 取得或設定略過可用更新的按鈕文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? DismissButtonText { get; set; }

    /// <summary>
    /// 取得或設定取消下載的按鈕文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? CancelDownloadButtonText { get; set; }

    /// <summary>
    /// 取得或設定「套用並重新啟動」按鈕的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? ApplyButtonText { get; set; }

    /// <summary>
    /// 取得或設定按下套用後，按鈕停用期間顯示的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? RestartingText { get; set; }

    /// <summary>
    /// 取得或設定版本說明區塊的標題。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? ReleaseNotesTitle { get; set; }

    /// <summary>
    /// 取得或設定目前版本標籤的格式，<c>{0}</c> 代入目前版本。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? CurrentVersionFormat { get; set; }

    /// <summary>
    /// 取得或設定略過可用更新後顯示的訊息。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? DismissedMessage { get; set; }

    /// <summary>
    /// 取得或設定取消下載後顯示的訊息。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? DownloadCancelledMessage { get; set; }

    /// <summary>
    /// 取得或設定「已是最新版本」文字的格式，<c>{0}</c> 代入目前版本。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? UpToDateTextFormat { get; set; }

    /// <summary>
    /// 取得或設定「有新版本可用」標題的格式，<c>{0}</c> 代入新版本。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? AvailableTitleFormat { get; set; }

    /// <summary>
    /// 取得或設定手動下載模式下，新版本可用時的提示文字。
    /// </summary>
    /// <value>
    /// 為 <see langword="null" /> 時使用語系資源的預設文字；<see cref="ShowDownloadMode" /> 為 <see langword="false" /> 時不顯示預設文字，指定的文字照常顯示。
    /// </value>
    [Parameter]
    public string? ManualModeHint { get; set; }

    /// <summary>
    /// 取得或設定使用者取消下載後，新版本可用時的提示文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? DownloadCancelledHint { get; set; }

    /// <summary>
    /// 取得或設定下載進度標籤的格式，<c>{0}</c> 代入新版本。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? DownloadProgressFormat { get; set; }

    /// <summary>
    /// 取得或設定「已下載完成」標題的格式，<c>{0}</c> 代入新版本。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? ReadyTitleFormat { get; set; }

    /// <summary>
    /// 取得或設定「已下載完成」標題下方的說明文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? ReadyDescription { get; set; }

    /// <summary>
    /// 取得或設定套用被取消時提示的前綴，有原因時顯示為「前綴：原因」。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? ApplyCancelledPrefix { get; set; }

    /// <summary>
    /// 取得或設定自訂狀態文字的選擇函式，只用於未安裝、尚未檢查、檢查中、套用中與失敗五個階段；回傳 <see langword="null" /> 時使用預設文字。
    /// </summary>
    [Parameter]
    public Func<UpdateState, string?>? StatusTextSelector { get; set; }

    /// <summary>
    /// 取得或設定顯示在面板底部的 App 專屬設定，例如自訂更新來源。
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    // 每次 render 讀同一份狀態快照，避免同一次 render 中各處讀到服務在中途改變的不同狀態。快照在初始化與 renderer 處理服務通知時更新。
    private UpdateState State => snapshot;

    private string TitleText => Title ?? UpdateTexts.DefaultTitle;

    private string DescriptionText => Description
        ?? (ShowDownloadMode ? UpdateTexts.DefaultDescription : UpdateTexts.DefaultDescriptionWithoutDownloadMode);

    private string AutoCheckLabelText => AutoCheckLabel ?? UpdateTexts.AutoCheckLabel;

    private string ModeLegendText => ModeLegend ?? UpdateTexts.ModeLegend;

    private string ResolvedAutomaticModeText => AutomaticModeText ?? UpdateTexts.AutomaticModeText;

    private string ResolvedManualModeText => ManualModeText ?? UpdateTexts.ManualModeText;

    private string ResolvedCheckButtonText => CheckButtonText ?? UpdateTexts.CheckButton;

    private string ResolvedDownloadButtonText => DownloadButtonText ?? UpdateTexts.DownloadButton;

    private string ResolvedDismissButtonText => DismissButtonText ?? UpdateTexts.DismissButton;

    private string ResolvedCancelDownloadButtonText => CancelDownloadButtonText ?? UpdateTexts.CancelDownloadButton;

    private string ResolvedApplyButtonText => ApplyButtonText ?? UpdateTexts.ApplyButton;

    private string ResolvedRestartingText => RestartingText ?? UpdateTexts.RestartingText;

    private string ReleaseNotesTitleText => ReleaseNotesTitle ?? UpdateTexts.ReleaseNotesTitle;

    private string CurrentVersionFormatText => CurrentVersionFormat ?? UpdateTexts.CurrentVersionFormat;

    private string DismissedMessageText => DismissedMessage ?? UpdateTexts.DismissedMessage;

    private string DownloadCancelledMessageText => DownloadCancelledMessage ?? UpdateTexts.DownloadCancelledMessage;

    private string UpToDateTextFormatText => UpToDateTextFormat ?? UpdateTexts.UpToDateTextFormat;

    private string AvailableTitleFormatText => AvailableTitleFormat ?? UpdateTexts.AvailableTitleFormat;

    private string ManualModeHintText => ManualModeHint ?? UpdateTexts.ManualModeHint;

    private string DownloadCancelledHintText => DownloadCancelledHint ?? UpdateTexts.DownloadCancelledHint;

    private string DownloadProgressFormatText => DownloadProgressFormat ?? UpdateTexts.DownloadProgressFormat;

    private string ReadyTitleFormatText => ReadyTitleFormat ?? UpdateTexts.ReadyTitleFormat;

    private string ReadyDescriptionText => ReadyDescription ?? UpdateTexts.ReadyDescription;

    private string ApplyCancelledPrefixText => ApplyCancelledPrefix ?? UpdateTexts.ApplyCancelledPrefix;

    private string CurrentVersionText => string.Format(System.Globalization.CultureInfo.CurrentCulture, CurrentVersionFormatText, State.CurrentVersion);

    private string StatusText {
        get {
            UpdateState state = State;
            switch (state.Phase) {
                case UpdatePhase.UpToDate:
                    return UpdateTexts.FormatVersioned(UpToDateTextFormatText, state.CurrentVersion, UpdateTexts.GetStatus(state));
                case UpdatePhase.Available:
                    return UpdateTexts.FormatVersioned(AvailableTitleFormatText, state.AvailableVersion, UpdateTexts.GetStatus(state));
                case UpdatePhase.Downloading:
                    return UpdateTexts.FormatVersioned(DownloadProgressFormatText, state.AvailableVersion, UpdateTexts.DownloadProgressLabel);
                case UpdatePhase.Ready:
                    return UpdateTexts.FormatVersioned(ReadyTitleFormatText, state.AvailableVersion, UpdateTexts.GetStatus(state));
                default:
                    return StatusTextSelector?.Invoke(state) ?? UpdateTexts.GetStatus(state);
            }
        }
    }

    private UpdateDownloadMode DownloadMode => UpdateService.DownloadMode;

    private bool AutoCheckEnabled => UpdateService.IsAutoCheckEnabled;

    private bool CanCheck => UpdateTexts.CanCheck(State.Phase);

    private bool IsRestarting => isRestarting || State.Phase == UpdatePhase.Applying;

    private bool CanApply => State.Phase == UpdatePhase.Ready && !IsRestarting && UpdateService.GetApplyAvailability().CanApply;

    private string? AvailableHint {
        get {
            if (downloadCancelledByUser) {
                return DownloadCancelledHintText;
            }

            if (DownloadMode != UpdateDownloadMode.Manual) {
                return null;
            }

            // 內建提示提及下載模式，選項隱藏時使用者看不到該模式，因此只顯示呼叫端指定的文字。
            return ShowDownloadMode ? ManualModeHintText : ManualModeHint;
        }
    }

    private string? NoticeText {
        get {
            // 欄位可能被事件執行緒同時清除，先捕獲到區域變數再判斷與使用。
            if (lastApplyResult is { } applyResult) {
                return UpdateTexts.GetApplyCancelled(ApplyCancelledPrefixText, applyResult.Reason);
            }

            return State.Phase == UpdatePhase.Ready ? UpdateService.GetApplyAvailability().Reason : null;
        }
    }

    /// <inheritdoc />
    public void Dispose() {
        UpdateService.StateChanged -= OnServiceChanged;
        UpdateService.ApplyAvailabilityChanged -= OnServiceChanged;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        snapshot = UpdateService.State;
        UpdateService.StateChanged += OnServiceChanged;
        UpdateService.ApplyAvailabilityChanged += OnServiceChanged;
    }

    private async Task CheckAsync() {
        lastApplyResult = null;
        await UpdateService.CheckAsync();
    }

    private async Task DownloadAsync() {
        lastApplyResult = null;
        downloadCancelledByUser = false;
        await UpdateService.DownloadAsync();
    }

    private void Dismiss() {
        if (UpdateService.DismissAvailableUpdate()) {
            Snackbar.Add(DismissedMessageText, Severity.Info);
        }
    }

    private void CancelDownload() {
        if (UpdateService.CancelDownload()) {
            downloadCancelledByUser = true;
            Snackbar.Add(DownloadCancelledMessageText, Severity.Info);
        }
    }

    private async Task ApplyAsync() {
        lastApplyResult = null;
        isRestarting = true;
        UpdateApplyResult result = await UpdateService.ApplyAndRestartAsync();
        if (result.Status is not (UpdateApplyStatus.Started or UpdateApplyStatus.Skipped)) {
            isRestarting = false;
            lastApplyResult = result;
        }
    }

    private Task OnAutoCheckChangedAsync(bool enabled) {
        return UpdateService.SetAutoCheckEnabledAsync(enabled);
    }

    private Task OnModeChangedAsync(UpdateDownloadMode mode) {
        return UpdateService.SetDownloadModeAsync(mode);
    }

    private void OnServiceChanged(object? sender, EventArgs e) {
        // 事件可能在服務的執行緒觸發；快照與下列旗標只在 renderer 的執行緒更新，
        // 使進行中的 render 不會讀到中途改變的狀態，旗標也與快照依同一份階段判定。
        _ = InvokeAsync(() => {
            snapshot = UpdateService.State;
            UpdatePhase phase = snapshot.Phase;

            // 狀態或可套用狀態改變後，先前的「已取消套用」提示已不適用。
            lastApplyResult = null;

            // 離開「可下載」與「下載中」階段後，取消下載的提示不再適用。
            if (phase is not (UpdatePhase.Available or UpdatePhase.Downloading)) {
                downloadCancelledByUser = false;
            }

            // 離開「可套用」與「套用中」階段後，套用按鈕的停用狀態不再適用。
            if (phase is not (UpdatePhase.Ready or UpdatePhase.Applying)) {
                isRestarting = false;
            }

            StateHasChanged();
        });
    }
}
