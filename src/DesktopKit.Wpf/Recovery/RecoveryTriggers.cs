namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 指定哪些事件會排程重建 WebView。沒有勾選的來源不會觸發重建。
/// </summary>
[Flags]
public enum RecoveryTriggers {
    /// <summary>
    /// 不使用任何自動觸發來源。
    /// </summary>
    None = 0,

    /// <summary>
    /// 工作階段解除鎖定。
    /// </summary>
    SessionUnlock = 1,

    /// <summary>
    /// 系統從睡眠或休眠恢復。
    /// </summary>
    PowerResume = 2,

    /// <summary>
    /// 顯示設定變更。
    /// </summary>
    /// <remarks>
    /// 收到事件後不一定重建。待處理的觸發只有顯示設定變更時，到期時比對全部螢幕的邊界與 DPI：
    /// 與 WebView 建立時相同，且控制項可見、畫面可呈現時略過重建；讀不到配置或判斷失敗時重建。
    /// 其餘情況持續到最後一次事件後 10 秒才重建，<c>DebounceDelay</c> 超過 10 秒時以它為準。
    /// </remarks>
    DisplaySettingsChanged = 4,

    /// <summary>
    /// WebView2 的 render 程序結束或沒有回應。
    /// </summary>
    RenderProcessFailed = 8,

    /// <summary>
    /// WebView2 的 browser 程序結束。
    /// </summary>
    BrowserProcessExited = 16,

    /// <summary>
    /// 已知的 WebView2 圖形例外，由 <c>BlazorWebViewHost.TryHandleUnhandledException</c> 判定。
    /// </summary>
    GraphicsException = 32,

    /// <summary>
    /// 遠端桌面連線至工作階段。預設不啟用。
    /// </summary>
    SessionRemoteConnect = 64,

    /// <summary>
    /// 主控台重新連線至工作階段。預設不啟用。
    /// </summary>
    SessionConsoleConnect = 128,

    /// <summary>
    /// 視窗由隱藏狀態還原（<c>IsVisible</c> 由 <see langword="false" /> 變為 <see langword="true" />）。預設不啟用。
    /// </summary>
    /// <remarks>
    /// 涵蓋所有讓視窗再次顯示的來源，例如系統匣、單一執行個體喚醒與 App 直接呼叫 <c>Show</c>。
    /// 第一次顯示不重建，最小化後還原也不重建，因為最小化不改變 <c>IsVisible</c>。
    /// 此來源略過 <c>DebounceDelay</c>，還原後立即排程重建，先前累積的其他原因併入同一次重建；視窗忙碌（例如仍為最小化）時仍延後。
    /// </remarks>
    WindowRestoredFromHidden = 256,

    /// <summary>
    /// 預設的觸發來源，不含遠端與主控台連線，也不含 <see cref="WindowRestoredFromHidden" />。
    /// </summary>
    Default = SessionUnlock | PowerResume | DisplaySettingsChanged | RenderProcessFailed | BrowserProcessExited | GraphicsException
}
