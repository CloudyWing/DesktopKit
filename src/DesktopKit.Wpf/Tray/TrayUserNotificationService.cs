using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以系統匣氣泡實作 <see cref="IUserNotificationService" />。
/// </summary>
/// <remarks>
/// <para>
/// 系統匣同時只能顯示一則氣泡，點擊時交還的資料歸屬於最近一則成功顯示的通知，後一則通知取代前一則。
/// 經由本服務顯示的通知，以及直接呼叫 <see cref="TrayIconService.TryShowBalloon(string, string, StatusKind, string?)" />
/// 四參數多載（帶識別資料）顯示的氣泡，被點擊時都會觸發 <see cref="Clicked" />；以不帶資料的多載顯示的氣泡不會觸發。
/// </para>
/// <para>
/// <see cref="Clicked" /> 在 UI 執行緒觸發。<see cref="TryShow" /> 回傳 <see langword="true" /> 只代表通知已交給系統，
/// 系統的專注或勿擾設定可能抑制氣泡。
/// </para>
/// <para>
/// 本服務由 App 以工廠方法註冊（需要 <c>Application</c> 已建立的 <see cref="TrayIconService" />），套件不自動註冊。
/// </para>
/// </remarks>
public sealed partial class TrayUserNotificationService : IUserNotificationService, IDisposable {
    private readonly IBalloonTray tray;
    private readonly bool showTrayIconIfHidden;
    private readonly ILogger logger;
    private volatile bool isDisposed;

    /// <summary>
    /// 初始化 <see cref="TrayUserNotificationService" /> 類別的新執行個體。
    /// </summary>
    /// <param name="tray">系統匣圖示服務。</param>
    /// <param name="options">選項；未傳入時使用預設值。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentNullException"><paramref name="tray" /> 為 <see langword="null" />。</exception>
    public TrayUserNotificationService(
        TrayIconService tray,
        TrayNotificationOptions? options = null,
        ILogger<TrayUserNotificationService>? logger = null
    ) : this(new TrayIconServiceBalloonTray(tray), options, logger) {
    }

    internal TrayUserNotificationService(
        IBalloonTray tray,
        TrayNotificationOptions? options = null,
        ILogger<TrayUserNotificationService>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(tray);

        this.tray = tray;
        showTrayIconIfHidden = options?.ShowTrayIconIfHidden ?? false;
        this.logger = logger ?? NullLogger<TrayUserNotificationService>.Instance;
        tray.BalloonActivated += OnBalloonActivated;
    }

    /// <inheritdoc />
    public event EventHandler<UserNotificationClickedEventArgs>? Clicked;

    /// <inheritdoc />
    public bool TryShow(UserNotification notification) {
        ArgumentNullException.ThrowIfNull(notification);

        if (isDisposed) {
            return false;
        }

        if (!tray.IsVisible && !(showTrayIconIfHidden && tray.TryShow())) {
            LogTrayNotVisible();
            return false;
        }

        // 即使 Data 為 null 也呼叫帶資料的多載，使點擊時能辨識這則氣泡屬於本服務。
        return tray.TryShowBalloon(notification.Title, notification.Message, notification.Kind, notification.Data);
    }

    /// <summary>
    /// 取消對系統匣圖示的事件訂閱。釋放之後 <see cref="TryShow" /> 回傳 <see langword="false" />，也不再觸發 <see cref="Clicked" />。
    /// </summary>
    public void Dispose() {
        if (isDisposed) {
            return;
        }

        isDisposed = true;
        tray.BalloonActivated -= OnBalloonActivated;
    }

    private void OnBalloonActivated(object? sender, TrayBalloonActivatedEventArgs e) {
        if (isDisposed || !e.IsTagged) {
            return;
        }

        EventHandler<UserNotificationClickedEventArgs>? handlers = Clicked;
        if (handlers is null) {
            return;
        }

        UserNotificationClickedEventArgs args = new(e.Data);
        foreach (Delegate handler in handlers.GetInvocationList()) {
            try {
                ((EventHandler<UserNotificationClickedEventArgs>)handler)(this, args);
            } catch (Exception exception) {
                LogClickedHandlerFailed(exception);
            }
        }
    }

    [LoggerMessage(EventId = 4801, Level = LogLevel.Debug, Message = "系統匣圖示不可見，通知未顯示。")]
    private partial void LogTrayNotVisible();

    [LoggerMessage(EventId = 4802, Level = LogLevel.Warning, Message = "Clicked 事件的處理常式擲出例外，已略過。")]
    private partial void LogClickedHandlerFailed(Exception exception);
}
