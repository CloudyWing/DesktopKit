namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣圖示的真實操作，包住 WinForms 的 <c>NotifyIcon</c>，讓控制邏輯可在不建立真實圖示的情況下驗證。
/// 所有成員都只會在 UI 執行緒呼叫。
/// </summary>
internal interface ITrayIconAdapter : IDisposable {
    event EventHandler? OpenRequested;

    event EventHandler? ExitRequested;

    event EventHandler? BalloonClicked;

    /// <summary>
    /// 建立圖示與選單，圖示建立後仍是隱藏的。失敗時擲出例外，且不得留下半成品，之後可再次呼叫。
    /// 選單文字為 <see langword="null" /> 時，每次開啟選單都顯示目前 UI 語系的內建文字。
    /// </summary>
    void Create(string toolTip, Uri? iconUri, string? openText, string? exitText);

    void SetVisible(bool isVisible);

    void ShowBalloon(string title, string message, TrayBalloonIcon icon, int timeoutMilliseconds);
}
