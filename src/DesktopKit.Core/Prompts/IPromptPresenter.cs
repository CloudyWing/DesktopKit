namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 在單一 WebView 內實際顯示通知與對話框的能力，由 UI 層的橋接元件實作。
/// </summary>
public interface IPromptPresenter {
    /// <summary>
    /// 顯示一則通知。
    /// </summary>
    /// <param name="kind">狀態類別。</param>
    /// <param name="message">通知文字。</param>
    void ShowSnackbar(StatusKind kind, string message);

    /// <summary>
    /// 顯示只有一個確定鈕的訊息對話框。
    /// </summary>
    /// <param name="title">標題。</param>
    /// <param name="message">訊息。</param>
    /// <param name="okText">確定鈕的文字。</param>
    /// <returns>使用者按下確定鈕時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    Task<bool> ShowMessageAsync(string title, string message, string okText);

    /// <summary>
    /// 顯示含確認與取消鈕的確認對話框。
    /// </summary>
    /// <param name="title">標題。</param>
    /// <param name="message">訊息。</param>
    /// <param name="confirmText">確認鈕的文字。</param>
    /// <param name="cancelText">取消鈕的文字。</param>
    /// <returns>使用者按下確認鈕時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText);
}
