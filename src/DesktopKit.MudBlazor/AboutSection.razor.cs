using System.Globalization;
using CloudyWing.DesktopKit.Core;
using global::MudBlazor;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 關於與診斷區塊，由三張卡片組成：應用程式版本與建置資訊、診斷資訊明細、授權與第三方聲明。
/// 複製診斷資訊需要 <see cref="IClipboardService" />，開啟記錄資料夾與資料資料夾需要 <see cref="IExternalLauncher" />，未註冊時對應按鈕不輸出。
/// </summary>
public partial class AboutSection : ComponentBase {
    private IClipboardService? clipboard;
    private IExternalLauncher? launcher;
    private bool[] expanded = [];
    private int noticeCount;
    private bool isBusy;

    /// <summary>
    /// 取得或設定應用程式名稱。
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string AppName { get; set; } = "";

    /// <summary>
    /// 取得或設定應用程式版本，通常由 <see cref="ApplicationVersion.FromAssembly" /> 取得。
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Version { get; set; } = "";

    /// <summary>
    /// 取得或設定建置資訊，例如建置日期與 commit，標籤與內容由應用程式決定，顯示在目前版本之後。
    /// </summary>
    [Parameter]
    public IReadOnlyList<DiagnosticItem> BuildItems { get; set; } = [];

    /// <summary>
    /// 取得或設定記錄資料夾的完整路徑；未設定時診斷資訊不含該欄位，開啟記錄資料夾的按鈕停用。
    /// </summary>
    [Parameter]
    public string? LogDirectory { get; set; }

    /// <summary>
    /// 取得或設定應用程式資料資料夾的完整路徑，有值時顯示開啟該資料夾的按鈕。不列入診斷資訊與複製內容。
    /// </summary>
    /// <value>為 <see langword="null" /> 或空白時不顯示按鈕。</value>
    /// <remarks>
    /// 資料夾不存在時不會建立，按下按鈕後顯示找不到資料夾的訊息。
    /// </remarks>
    [Parameter]
    public string? DataDirectory { get; set; }

    /// <summary>
    /// 取得或設定附加的診斷欄位，接在預設的版本、作業系統、.NET 版本與記錄資料夾之後，並一併複製。
    /// </summary>
    [Parameter]
    public IReadOnlyList<DiagnosticItem> AdditionalDiagnosticItems { get; set; } = [];

    /// <summary>
    /// 取得或設定第三方套件的授權聲明；沒有項目時不輸出授權卡片。
    /// </summary>
    [Parameter]
    public IReadOnlyList<ThirdPartyNotice> Notices { get; set; } = [];

    /// <summary>
    /// 取得或設定版本欄位的標籤。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? VersionLabel { get; set; }

    /// <summary>
    /// 取得或設定複製診斷資訊按鈕的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? CopyButtonText { get; set; }

    /// <summary>
    /// 取得或設定開啟記錄資料夾按鈕的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? OpenLogsButtonText { get; set; }

    /// <summary>
    /// 取得或設定開啟資料資料夾按鈕的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? OpenDataDirectoryButtonText { get; set; }

    /// <summary>
    /// 取得或設定診斷資訊卡片的標題。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? DiagnosticsTitle { get; set; }

    /// <summary>
    /// 取得或設定診斷資訊卡片的說明。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? DiagnosticsDescription { get; set; }

    /// <summary>
    /// 取得或設定授權卡片的標題。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? NoticesTitle { get; set; }

    /// <summary>
    /// 取得或設定授權卡片的說明。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? NoticesDescription { get; set; }

    /// <summary>
    /// 取得或設定全部展開按鈕的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? ExpandAllText { get; set; }

    /// <summary>
    /// 取得或設定全部收合按鈕的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? CollapseAllText { get; set; }

    private string VersionLabelText => VersionLabel ?? AboutTexts.VersionLabel;

    private string ResolvedCopyButtonText => CopyButtonText ?? AboutTexts.CopyButtonText;

    private string ResolvedOpenLogsButtonText => OpenLogsButtonText ?? AboutTexts.OpenLogsButtonText;

    private string ResolvedOpenDataDirectoryButtonText => OpenDataDirectoryButtonText ?? AboutTexts.OpenDataDirectoryButtonText;

    private string DiagnosticsTitleText => DiagnosticsTitle ?? AboutTexts.DiagnosticsTitle;

    private string DiagnosticsDescriptionText => DiagnosticsDescription ?? AboutTexts.DiagnosticsDescription;

    private string NoticesTitleText => NoticesTitle ?? AboutTexts.NoticesTitle;

    private string NoticesDescriptionText => NoticesDescription ?? AboutTexts.NoticesDescription;

    private string ResolvedExpandAllText => ExpandAllText ?? AboutTexts.ExpandAllText;

    private string ResolvedCollapseAllText => CollapseAllText ?? AboutTexts.CollapseAllText;

    // 呼叫端以 Razor 綁定可能為 null 的屬性時，`= []` 不生效，統一在使用處以空清單取代。
    private IReadOnlyList<DiagnosticItem> BuildItemsOrEmpty => BuildItems ?? [];

    private IReadOnlyList<DiagnosticItem> AdditionalItemsOrEmpty => AdditionalDiagnosticItems ?? [];

    private IReadOnlyList<ThirdPartyNotice> NoticesOrEmpty => Notices ?? [];

    private bool HasLogDirectory => !string.IsNullOrWhiteSpace(LogDirectory);

    private bool HasDataDirectory => !string.IsNullOrWhiteSpace(DataDirectory);

    private bool AllExpanded => expanded.Length > 0 && expanded.All(value => value);

    /// <inheritdoc />
    protected override void OnInitialized() {
        clipboard = Services.GetService(typeof(IClipboardService)) as IClipboardService;
        launcher = Services.GetService(typeof(IExternalLauncher)) as IExternalLauncher;
    }

    /// <inheritdoc />
    protected override void OnParametersSet() {
        int count = NoticesOrEmpty.Count;
        if (noticeCount != count) {
            // 聲明清單的筆數改變時，展開狀態重新起算，全部收合。
            noticeCount = count;
            expanded = new bool[noticeCount];
        }
    }

    private IReadOnlyList<DiagnosticItem> GetDiagnosticItems() {
        return [.. DiagnosticInfo.CreateDefault(Version, LogDirectory), .. AdditionalItemsOrEmpty];
    }

    private void ToggleAll() {
        bool target = !AllExpanded;
        Array.Fill(expanded, target);
    }

    private async Task CopyAsync() {
        // 按鈕的 Disabled 要等下一次 render 才生效，連點的第二次呼叫在這裡擋下，也避免提早解除 isBusy。
        if (isBusy) {
            return;
        }

        isBusy = true;
        try {
            bool copied = await clipboard!.TrySetTextAsync(DiagnosticInfo.Format(GetDiagnosticItems()));
            if (copied) {
                Snackbar.Add(AboutTexts.CopiedMessage, Severity.Success);
            } else {
                Snackbar.Add(AboutTexts.CopyFailedMessage, Severity.Error);
            }
        } finally {
            isBusy = false;
        }
    }

    private async Task OpenLogsAsync() {
        if (isBusy) {
            return;
        }

        string path = LogDirectory!;
        isBusy = true;
        try {
            bool created = false;

            // 相對路徑不建立資料夾，交給 IExternalLauncher 以 Rejected 拒絕，避免在工作目錄下誤建資料夾。
            if (Path.IsPathFullyQualified(path) && !Directory.Exists(path)) {
                try {
                    Directory.CreateDirectory(path);
                    created = true;
                } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) {
                    Snackbar.Add(AboutTexts.CreateFailedMessage, Severity.Error);
                    return;
                }
            }

            ExternalLaunchStatus status = await launcher!.OpenFolderAsync(path);
            if (status != ExternalLaunchStatus.Started) {
                Snackbar.Add(GetOpenFailedMessage(status), Severity.Error);
            } else if (created) {
                Snackbar.Add(string.Format(CultureInfo.CurrentCulture, AboutTexts.CreatedAndOpenedMessageFormat, path), Severity.Success);
            } else {
                Snackbar.Add(string.Format(CultureInfo.CurrentCulture, AboutTexts.OpenedMessageFormat, path), Severity.Info);
            }
        } finally {
            isBusy = false;
        }
    }

    private async Task OpenDataDirectoryAsync() {
        string? path = DataDirectory;
        if (isBusy || string.IsNullOrWhiteSpace(path)) {
            return;
        }

        isBusy = true;
        try {
            ExternalLaunchStatus status = await launcher!.OpenFolderAsync(path);
            if (status == ExternalLaunchStatus.Started) {
                Snackbar.Add(string.Format(CultureInfo.CurrentCulture, AboutTexts.DataDirectoryOpenedMessageFormat, path), Severity.Info);
            } else {
                Snackbar.Add(GetDataDirectoryOpenFailedMessage(status), Severity.Error);
            }
        } finally {
            isBusy = false;
        }
    }

    private static string GetDataDirectoryOpenFailedMessage(ExternalLaunchStatus status) {
        return status switch {
            ExternalLaunchStatus.Rejected => AboutTexts.DataDirectoryOpenRejectedMessage,
            ExternalLaunchStatus.NotFound => AboutTexts.DataDirectoryOpenNotFoundMessage,
            _ => AboutTexts.DataDirectoryOpenFailedMessage
        };
    }

    // 只有 Failed 是暫時性的，重試可能成功；Rejected 與 NotFound 重試不會改變結果，改以各自的原因提示。
    private static string GetOpenFailedMessage(ExternalLaunchStatus status) {
        return status switch {
            ExternalLaunchStatus.Rejected => AboutTexts.OpenRejectedMessage,
            ExternalLaunchStatus.NotFound => AboutTexts.OpenNotFoundMessage,
            _ => AboutTexts.OpenFailedMessage
        };
    }
}
