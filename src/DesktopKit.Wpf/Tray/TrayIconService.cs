using System.Windows;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣圖示：右鍵選單由 Windows 繪製，「開啟」固定在最上方、「結束」固定在最下方，中間可加入 App 的自訂項目與一層子選單
/// （<see cref="TrayIconOptions.MenuItems" />），並可在選單開啟前更新項目（<see cref="TrayIconOptions.MenuOpening" />）；
/// 另支援雙擊開啟與氣泡通知。圖示延遲到 <see cref="TryShow" /> 才建立。
/// </summary>
/// <remarks>
/// <para>
/// 建構時捕捉 <c>Application.Current.Dispatcher</c>，因此必須在 <c>Application</c> 建立之後建構；所有操作都會切到 UI 執行緒。
/// 公開 API 不暴露 WinForms 型別，引用端不需要啟用 <c>UseWindowsForms</c>。
/// 圖示的可見性規則（例如只在縮到系統匣時顯示）屬 App 邏輯，由 App 依自己的設定呼叫 <see cref="TryShow" /> 與 <see cref="Hide" />。
/// </para>
/// <para>
/// UI 執行緒停止後由其他執行緒呼叫成員不會擲出例外（空白提示文字除外）：顯示圖示與氣泡的方法回傳 <see langword="false" />，
/// <see cref="SetToolTip" /> 與 <see cref="Hide" /> 沒有作用，<see cref="Dispose" /> 只把服務標記為已釋放並更新 <see cref="IsVisible" />，之後的呼叫不再顯示圖示。
/// </para>
/// <para>
/// 系統匣同時只能顯示一則氣泡，點擊事件本身不帶識別。帶資料的氣泡（<see cref="TryShowBalloon(string, string, StatusKind, string?)" />）
/// 的資料歸屬於最近一則成功顯示的氣泡，後一則氣泡取代前一則；使用者點擊時先觸發 <see cref="BalloonClicked" />，
/// 再觸發 <see cref="BalloonActivated" /> 並清空記下的資料。氣泡逾時或被使用者關閉不會清空資料，圖示隱藏或釋放才會一併清空。
/// 以不帶資料的多載顯示的氣泡，點擊時 <see cref="BalloonActivated" /> 的 <see cref="TrayBalloonActivatedEventArgs.IsTagged" /> 為 <see langword="false" />。
/// </para>
/// </remarks>
public sealed class TrayIconService : IDisposable {
    private readonly TrayIconController controller;

    /// <summary>
    /// 初始化 <see cref="TrayIconService" /> 類別的新執行個體。
    /// </summary>
    /// <param name="options">系統匣圖示選項。</param>
    /// <param name="logger">記錄器。</param>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的提示文字為空白，或 <see cref="TrayIconOptions.MenuItems" /> 含 <see langword="null" />。</exception>
    /// <exception cref="InvalidOperationException"><c>Application</c> 尚未建立。</exception>
    public TrayIconService(TrayIconOptions options, ILogger<TrayIconService>? logger = null) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ToolTip);

        Application application = Application.Current
            ?? throw new InvalidOperationException("必須在 Application 建立之後才能建立系統匣圖示。");

        // 複製選項，避免建構後的修改影響延遲建立的圖示。
        TrayIconOptions snapshot = options.Snapshot();
        controller = new TrayIconController(
            snapshot,
            new NotifyIconAdapter(),
            new WpfUiDispatcher(application.Dispatcher),
            logger ?? NullLogger<TrayIconService>.Instance
        );
        controller.OpenRequested += (_, e) => OpenRequested?.Invoke(this, e);
        controller.ExitRequested += (_, e) => ExitRequested?.Invoke(this, e);
        controller.BalloonClicked += (_, e) => BalloonClicked?.Invoke(this, e);
        controller.BalloonActivated += (_, e) => BalloonActivated?.Invoke(this, e);
    }

    /// <summary>
    /// 在使用者選擇選單「開啟」或雙擊圖示時發生。
    /// </summary>
    public event EventHandler? OpenRequested;

    /// <summary>
    /// 在使用者選擇選單「結束」時發生。
    /// </summary>
    public event EventHandler? ExitRequested;

    /// <summary>
    /// 在使用者點擊氣泡通知時發生。
    /// </summary>
    public event EventHandler? BalloonClicked;

    /// <summary>
    /// 在使用者點擊氣泡通知時發生，引數帶有被點擊氣泡的資料；發生在 <see cref="BalloonClicked" /> 之後。
    /// </summary>
    public event EventHandler<TrayBalloonActivatedEventArgs>? BalloonActivated;

    /// <summary>
    /// 取得圖示目前是否顯示。
    /// </summary>
    /// <remarks>
    /// UI 執行緒停止後維持最後的狀態，<see cref="Dispose" /> 之後為 <see langword="false" />。
    /// </remarks>
    public bool IsVisible => controller.IsVisible;

    /// <summary>
    /// 顯示圖示，第一次呼叫時才建立。建立或顯示失敗時不擲出例外，只寫入記錄，下次呼叫會重試。
    /// </summary>
    /// <returns>圖示已顯示時為 <see langword="true" />；失敗、已釋放或 UI 執行緒已停止時為 <see langword="false" />。</returns>
    public bool TryShow() {
        return controller.TryShow();
    }

    /// <summary>
    /// 更換圖示的提示文字。圖示已建立時立即更新且不重新建立圖示，尚未建立時於第一次顯示使用新文字。
    /// </summary>
    /// <remarks>
    /// 可從任何執行緒呼叫，會切到 UI 執行緒並同步返回；多個執行緒同時呼叫時，最後在 UI 執行緒執行者的文字生效。
    /// 超過 127 個字元（UTF-16）時截短，不拆開代理配對。套用失敗時不擲出例外，只寫入記錄，下一次呼叫本方法或
    /// <see cref="TryShow" /> 時重試。釋放之後的呼叫不會有作用。UI 執行緒停止後由其他執行緒以有效文字呼叫沒有作用。
    /// </remarks>
    /// <param name="toolTip">新的提示文字。</param>
    /// <exception cref="ArgumentNullException"><paramref name="toolTip" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="toolTip" /> 為空字串或只有空白。</exception>
    public void SetToolTip(string toolTip) {
        controller.SetToolTip(toolTip);
    }

    /// <summary>
    /// 隱藏圖示但不釋放，之後可再呼叫 <see cref="TryShow" />。
    /// </summary>
    /// <remarks>
    /// UI 執行緒停止後由其他執行緒呼叫沒有作用。
    /// </remarks>
    public void Hide() {
        controller.Hide();
    }

    /// <summary>
    /// 顯示 <see cref="StatusKind.Info" /> 氣泡通知 5 秒。圖示尚未顯示時不會自動建立。
    /// </summary>
    /// <param name="title">通知標題。</param>
    /// <param name="message">通知內容。</param>
    /// <returns>已顯示時為 <see langword="true" />；圖示未顯示、顯示失敗或 UI 執行緒已停止時為 <see langword="false" />。</returns>
    public bool TryShowBalloon(string title, string message) {
        return controller.TryShowBalloon(title, message, StatusKind.Info);
    }

    /// <summary>
    /// 顯示氣泡通知 5 秒。圖示尚未顯示時不會自動建立。
    /// </summary>
    /// <param name="title">通知標題。</param>
    /// <param name="message">通知內容。</param>
    /// <param name="kind">通知的狀態類別，對應氣泡的圖示。</param>
    /// <returns>已顯示時為 <see langword="true" />；圖示未顯示、顯示失敗或 UI 執行緒已停止時為 <see langword="false" />。</returns>
    public bool TryShowBalloon(string title, string message, StatusKind kind) {
        return controller.TryShowBalloon(title, message, kind);
    }

    /// <summary>
    /// 顯示帶識別資料的氣泡通知 5 秒，使用者點擊時由 <see cref="BalloonActivated" /> 交還資料。圖示尚未顯示時不會自動建立。
    /// </summary>
    /// <param name="title">通知標題。</param>
    /// <param name="message">通知內容。</param>
    /// <param name="kind">通知的狀態類別，對應氣泡的圖示。</param>
    /// <param name="data">識別資料，可為 <see langword="null" />；<see cref="BalloonActivated" /> 的 <see cref="TrayBalloonActivatedEventArgs.IsTagged" /> 一律為 <see langword="true" />。</param>
    /// <returns>已顯示時為 <see langword="true" />；圖示未顯示、顯示失敗或 UI 執行緒已停止時為 <see langword="false" />，失敗時不更新記下的資料。</returns>
    public bool TryShowBalloon(string title, string message, StatusKind kind, string? data) {
        return controller.TryShowBalloon(title, message, kind, data, true);
    }

    /// <summary>
    /// 釋放圖示與選單。釋放之後的呼叫不會有作用。
    /// </summary>
    /// <remarks>
    /// UI 執行緒停止後由其他執行緒呼叫時不擲出例外，<see cref="IsVisible" /> 變為 <see langword="false" />。
    /// 圖示資源不從其他執行緒釋放，程序結束後圖示可能殘留到滑鼠移過。
    /// </remarks>
    public void Dispose() {
        controller.Dispose();
    }
}
