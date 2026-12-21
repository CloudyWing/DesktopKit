namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// App 程式碼使用的畫面內通知與對話框服務，核心不依賴任何 UI 框架。
/// </summary>
/// <remarks>
/// 沒有任何作用中的 presenter、presenter 顯示失敗，或顯示對話框的 WebView 被釋放時，
/// 對話框方法一律回傳 <see langword="false" />，不向呼叫端擲出例外，也不會一直等待。
/// </remarks>
public interface IPromptService {
    /// <summary>
    /// 顯示一則通知。沒有作用中的 presenter 時丟棄，顯示失敗時只寫入記錄。
    /// </summary>
    /// <param name="kind">狀態類別。</param>
    /// <param name="message">通知文字。</param>
    /// <exception cref="ArgumentNullException"><paramref name="message" /> 為 <see langword="null" />。</exception>
    void Notify(StatusKind kind, string message);

    /// <summary>
    /// 顯示只有一個確定鈕的訊息對話框，並等待使用者回應。
    /// </summary>
    /// <param name="title">標題。</param>
    /// <param name="message">訊息。</param>
    /// <param name="options">確定鈕的文字；為 <see langword="null" /> 時使用語系資源的確認文字。</param>
    /// <returns>使用者按下確定鈕時為 <see langword="true" />；以其他方式關閉、無法顯示或對話框消失時為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="title" /> 或 <paramref name="message" /> 為 <see langword="null" />。</exception>
    Task<bool> ShowMessageAsync(string title, string message, MessageOptions? options = null);

    /// <summary>
    /// 顯示含確認與取消鈕的確認對話框，並等待使用者回應。
    /// </summary>
    /// <param name="title">標題。</param>
    /// <param name="message">訊息。</param>
    /// <param name="options">確認與取消鈕的文字；為 <see langword="null" /> 時兩個按鈕都使用語系資源的預設文字。</param>
    /// <returns>使用者按下確認鈕時為 <see langword="true" />；取消、無法顯示或對話框消失時為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="title" /> 或 <paramref name="message" /> 為 <see langword="null" />。</exception>
    Task<bool> ConfirmAsync(string title, string message, ConfirmOptions? options = null);
}
