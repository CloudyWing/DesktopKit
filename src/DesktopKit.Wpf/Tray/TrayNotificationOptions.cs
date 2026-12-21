namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="TrayUserNotificationService" /> 的選項。
/// </summary>
public sealed class TrayNotificationOptions {
    /// <summary>
    /// 取得或設定一個值，用以指出系統匣圖示不可見時，是否先顯示圖示再顯示通知。
    /// </summary>
    /// <value>預設為 <see langword="false" />：圖示可見性規則屬 App 邏輯，通知服務不改變圖示的可見性，圖示不可見時 <c>TryShow</c> 回傳 <see langword="false" />。</value>
    public bool ShowTrayIconIfHidden { get; set; }
}
