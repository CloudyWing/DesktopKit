namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 提供 <see cref="IUserNotificationService.Clicked" /> 事件的資料。
/// </summary>
public sealed class UserNotificationClickedEventArgs : EventArgs {
    /// <summary>
    /// 初始化 <see cref="UserNotificationClickedEventArgs" /> 類別的新執行個體。
    /// </summary>
    /// <param name="data">被點擊通知的識別資料。</param>
    public UserNotificationClickedEventArgs(string? data) {
        Data = data;
    }

    /// <summary>
    /// 取得被點擊通知的 <see cref="UserNotification.Data" />。
    /// </summary>
    public string? Data { get; }
}
