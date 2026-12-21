using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 包住頁面內容的錯誤畫面。內容發生未處理的例外時，改顯示「這個畫面發生錯誤」與「重試」，
/// 例外交給 <see cref="ILogger" /> 記錄，畫面上不顯示例外訊息、型別名稱或堆疊。
/// </summary>
/// <remarks>
/// <para>
/// 在 App 的 layout 以 <c>&lt;PageErrorBoundary&gt;@Body&lt;/PageErrorBoundary&gt;</c> 包住頁面內容，
/// AppBar 與導覽不在邊界內，錯誤發生時仍可切換頁面。切換頁面時會自動重置，錯誤畫面不會跨頁殘留。
/// </para>
/// <para>
/// 元件需要 App 已註冊記錄服務（<c>AddLogging</c>），未註冊時建立元件會擲出例外。
/// </para>
/// </remarks>
public partial class PageErrorBoundary : ErrorBoundaryBase, IDisposable {
    private readonly ILogger<PageErrorBoundary> logger;
    private readonly NavigationManager navigation;

    /// <summary>
    /// 初始化錯誤畫面元件，由相依性注入提供參數。
    /// </summary>
    /// <param name="logger">記錄未處理例外的記錄器。</param>
    /// <param name="navigation">導覽管理員，用於切換頁面時重置錯誤狀態。</param>
    public PageErrorBoundary(ILogger<PageErrorBoundary> logger, NavigationManager navigation) {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(navigation);

        this.logger = logger;
        this.navigation = navigation;
    }

    /// <inheritdoc />
    public void Dispose() {
        navigation.LocationChanged -= OnLocationChanged;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        navigation.LocationChanged += OnLocationChanged;
    }

    /// <inheritdoc />
    protected override Task OnErrorAsync(Exception exception) {
        LogUnhandledException(exception);
        return Task.CompletedTask;
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e) {
        // 事件可能在非 UI 執行緒觸發；只有錯誤狀態才重置，避免正常頁面因導覽而重繪。
        _ = InvokeAsync(() => {
            if (CurrentException is not null) {
                Recover();
            }
        });
    }

    [LoggerMessage(EventId = 3101, Level = LogLevel.Error, Message = "頁面內容發生未處理的例外。")]
    private partial void LogUnhandledException(Exception exception);
}
