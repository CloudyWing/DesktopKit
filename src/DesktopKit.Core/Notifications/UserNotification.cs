namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 要顯示給使用者的通知。
/// </summary>
public sealed class UserNotification {
    /// <summary>
    /// 初始化 <see cref="UserNotification" /> 類別的新執行個體。
    /// </summary>
    /// <param name="title">通知標題。</param>
    /// <param name="message">通知內容。</param>
    /// <exception cref="ArgumentException"><paramref name="title" /> 或 <paramref name="message" /> 為空白。</exception>
    public UserNotification(string title, string message) {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Title = title;
        Message = message;
    }

    /// <summary>
    /// 取得通知標題。
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// 取得通知內容。
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// 取得或設定通知的狀態類別，預設為 <see cref="StatusKind.Info" />。
    /// </summary>
    public StatusKind Kind { get; init; } = StatusKind.Info;

    /// <summary>
    /// 取得或設定識別資料，使用者點擊通知時由 <see cref="IUserNotificationService.Clicked" /> 交還。
    /// </summary>
    /// <value>由 App 自行定義內容的不透明字串，通知服務不解讀也不序列化；預設為 <see langword="null" />。</value>
    public string? Data { get; init; }
}
