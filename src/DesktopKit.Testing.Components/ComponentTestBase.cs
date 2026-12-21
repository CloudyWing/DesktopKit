using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace CloudyWing.DesktopKit.Testing.Components;

/// <summary>
/// bUnit 元件測試的共用基底，負責建立與釋放 <see cref="BunitContext" /> 並註冊 MudBlazor 服務。
/// 不依賴特定測試框架，由各框架以自己的生命週期屬性呼叫 <see cref="SetUpContext" /> 與
/// <see cref="TearDownContextAsync" />。
/// </summary>
/// <remarks>
/// 測試框架可能讓同一個 fixture 實例執行多個測試，每個測試都需要新的內容，因此不以建構函式與
/// <see cref="IDisposable" /> 管理內容。
/// </remarks>
public abstract class ComponentTestBase {
    private BunitContext? context;

    /// <summary>
    /// 取得目前測試的 bUnit 內容。
    /// </summary>
    /// <exception cref="InvalidOperationException">尚未呼叫 <see cref="SetUpContext" /> 時。</exception>
    protected BunitContext Context
        => context ?? throw new InvalidOperationException("bUnit 內容尚未建立，請先呼叫 SetUpContext。");

    /// <summary>
    /// 建立 bUnit 內容：JSInterop 為寬鬆模式，註冊 MudBlazor 服務並停用彈出層容器檢查，
    /// 最後呼叫 <see cref="ConfigureContext" />。
    /// </summary>
    /// <exception cref="InvalidOperationException">前一個內容尚未以 <see cref="TearDownContextAsync" /> 釋放時。</exception>
    public void SetUpContext() {
        if (context is not null) {
            throw new InvalidOperationException("前一個 bUnit 內容尚未釋放，請先呼叫 TearDownContextAsync。");
        }

        BunitContext created = new();
        created.JSInterop.Mode = JSRuntimeMode.Loose;
        created.Services.AddMudServices(options => options.PopoverOptions.CheckForPopoverProvider = false);
        context = created;
        ConfigureContext(created);
    }

    /// <summary>
    /// 釋放並清除 bUnit 內容。尚未建立內容時不做任何事。
    /// </summary>
    /// <returns>表示非同步釋放作業的工作。</returns>
    public async ValueTask TearDownContextAsync() {
        BunitContext? current = context;
        context = null;

        if (current is not null) {
            // MudBlazor 部分服務只實作 IAsyncDisposable，同步釋放會擲出例外。
            await current.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 在內容建立後讓衍生類別追加服務註冊或 JSInterop 設定，預設不做任何事。
    /// </summary>
    /// <param name="context">剛建立的 bUnit 內容。</param>
    protected virtual void ConfigureContext(BunitContext context) {
    }

    /// <summary>
    /// 繪製 <see cref="MudPopoverProvider" />。
    /// </summary>
    /// <returns>已繪製的彈出層容器。</returns>
    protected IRenderedComponent<MudPopoverProvider> RenderPopoverProvider() {
        return Context.Render<MudPopoverProvider>();
    }

    /// <summary>
    /// 先繪製 <see cref="MudPopoverProvider" />，再繪製並回傳 <see cref="MudDialogProvider" />。
    /// </summary>
    /// <returns>已繪製的對話框容器。</returns>
    protected IRenderedComponent<MudDialogProvider> RenderDialogProvider() {
        RenderPopoverProvider();
        return Context.Render<MudDialogProvider>();
    }

    /// <summary>
    /// 繪製 <see cref="MudSnackbarProvider" />。
    /// </summary>
    /// <returns>已繪製的通知容器。</returns>
    protected IRenderedComponent<MudSnackbarProvider> RenderSnackbarProvider() {
        return Context.Render<MudSnackbarProvider>();
    }
}
