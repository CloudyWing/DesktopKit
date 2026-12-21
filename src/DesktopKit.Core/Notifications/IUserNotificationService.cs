namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 顯示使用者通知的服務介面，通知可附識別資料，使用者點擊時交還給訂閱者。
/// </summary>
/// <remarks>
/// <para>
/// 呼叫端只依賴本介面，不需要參考提供實作的套件，日後更換通知機制時只需更換服務註冊。
/// </para>
/// <para>
/// <see cref="TryShow" /> 可由任何執行緒呼叫。<see cref="Clicked" /> 的觸發執行緒由實作決定，
/// 處理常式不得假設在 UI 執行緒，需要操作視窗時自行切換。
/// </para>
/// </remarks>
public interface IUserNotificationService {
    /// <summary>
    /// 在使用者點擊通知時發生，引數帶回該通知的 <see cref="UserNotification.Data" />。
    /// </summary>
    event EventHandler<UserNotificationClickedEventArgs>? Clicked;

    /// <summary>
    /// 顯示通知。
    /// </summary>
    /// <remarks>
    /// 回傳 <see langword="true" /> 只代表通知已交給系統顯示，不保證使用者看見；系統的專注或勿擾設定可能抑制通知，
    /// 呼叫端無法得知。
    /// </remarks>
    /// <param name="notification">要顯示的通知。</param>
    /// <returns>若通知已交給系統顯示則為 <see langword="true" />；實作無法顯示（例如系統匣圖示不可見）時為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="notification" /> 為 <see langword="null" />。</exception>
    bool TryShow(UserNotification notification);
}
