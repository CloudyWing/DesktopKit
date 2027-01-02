namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣圖示的真實操作，包住 WinForms 的 <c>NotifyIcon</c> 與原生選單，讓控制邏輯可在不建立真實圖示的情況下驗證。
/// 所有成員都只會在 UI 執行緒呼叫。
/// </summary>
internal interface ITrayIconAdapter : IDisposable {
    /// <summary>
    /// 在使用者雙擊圖示時發生。
    /// </summary>
    event EventHandler? OpenRequested;

    /// <summary>
    /// 在使用者要求顯示選單（右鍵放開）時發生，於 UI 執行緒觸發。
    /// </summary>
    event EventHandler? MenuRequested;

    event EventHandler? BalloonClicked;

    /// <summary>
    /// 建立圖示，圖示建立後仍是隱藏的。失敗時擲出例外，且不得留下半成品，之後可再次呼叫。
    /// </summary>
    void Create(string toolTip, Uri? iconUri);

    void SetVisible(bool isVisible);

    /// <summary>
    /// 更換已建立圖示的提示文字，不重新建立圖示。
    /// </summary>
    /// <param name="toolTip">不超過 <see cref="TrayToolTipText.MaxLength" /> 個字元的提示文字。</param>
    void SetToolTip(string toolTip);

    void ShowBalloon(string title, string message, TrayBalloonIcon icon, int timeoutMilliseconds);

    /// <summary>
    /// 顯示選單，同步等到選單關閉。
    /// </summary>
    /// <param name="layout">選單的節點樹。</param>
    /// <returns>被選的命令 ID；沒有選任何項目時為 0。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="layout" /> 為 <see langword="null" />。</exception>
    /// <exception cref="InvalidOperationException">圖示尚未建立或已釋放。</exception>
    /// <exception cref="ObjectDisposedException">原生選單已釋放。</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">建立選單、附加項目或取得游標位置失敗。</exception>
    int ShowMenu(TrayMenuLayout layout);
}
