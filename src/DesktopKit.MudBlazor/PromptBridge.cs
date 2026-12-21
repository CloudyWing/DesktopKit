using CloudyWing.DesktopKit.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MudBlazor;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 把 <see cref="IPromptService" /> 的通知與對話框顯示在目前 WebView 內的橋接元件，沒有任何畫面輸出。
/// </summary>
/// <remarks>
/// 每個 WebView 各放一份。初始化時登錄成為作用中的 presenter，釋放時登出，
/// 讓等待中的對話框呼叫回傳 <see langword="false" />。需要 <c>MudDialogProvider</c> 與 <c>MudSnackbarProvider</c>，
/// 使用 <see cref="AppShell" /> 時已包含。
/// </remarks>
public sealed partial class PromptBridge : ComponentBase, IPromptPresenter, IDisposable {
    private static readonly DialogOptions Options = new() {
        CloseButton = false,
        CloseOnEscapeKey = true,
        BackdropClick = false,
        MaxWidth = MaxWidth.Small,
        FullWidth = true
    };

    private readonly IPromptPresenterRegistry registry;
    private readonly ISnackbar snackbar;
    private readonly IDialogService dialogService;
    private readonly ILogger<PromptBridge> logger;
    private IDisposable? registration;

    /// <summary>
    /// 初始化橋接元件，由相依性注入提供參數。
    /// </summary>
    /// <param name="registry">presenter 登錄。</param>
    /// <param name="snackbar">MudBlazor 的 Snackbar 服務。</param>
    /// <param name="dialogService">MudBlazor 的對話框服務。</param>
    /// <param name="logger">記錄器，用於記錄顯示通知失敗；未註冊記錄服務時不記錄。</param>
    public PromptBridge(
        IPromptPresenterRegistry registry,
        ISnackbar snackbar,
        IDialogService dialogService,
        ILogger<PromptBridge>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(snackbar);
        ArgumentNullException.ThrowIfNull(dialogService);

        this.registry = registry;
        this.snackbar = snackbar;
        this.dialogService = dialogService;
        this.logger = logger ?? NullLogger<PromptBridge>.Instance;
    }

    /// <inheritdoc />
    public void Dispose() {
        registration?.Dispose();
        registration = null;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    public void ShowSnackbar(StatusKind kind, string message) {
        _ = ShowSnackbarCoreAsync(kind, message);
    }

    /// <inheritdoc />
    public async Task<bool> ShowMessageAsync(string title, string message, string okText) {
        bool? result = null;
        await InvokeAsync(async () => {
            result = await dialogService.ShowMessageBoxAsync(title, message, yesText: okText, options: Options);
        });

        return result == true;
    }

    /// <inheritdoc />
    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText) {
        bool? result = null;
        await InvokeAsync(async () => {
            result = await dialogService.ShowMessageBoxAsync(
                title,
                message,
                yesText: confirmText,
                noText: cancelText,
                options: Options
            );
        });

        return result == true;
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        // 每個 WebView 各有一份元件，登錄後成為作用中的 presenter；元件釋放時登出。
        registration = registry.Attach(this);
    }

    private async Task ShowSnackbarCoreAsync(StatusKind kind, string message) {
        // 通知排程到 renderer 之後才發生的例外不會回到呼叫端，在這裡觀察並記錄，避免遺失。
        try {
            await InvokeAsync(() => {
                snackbar.Add(message, kind.ToSeverity());
            });
        } catch (Exception exception) {
            LogSnackbarFailed(exception);
        }
    }

    [LoggerMessage(EventId = 3201, Level = LogLevel.Warning, Message = "顯示 Snackbar 通知失敗。")]
    private partial void LogSnackbarFailed(Exception exception);
}
