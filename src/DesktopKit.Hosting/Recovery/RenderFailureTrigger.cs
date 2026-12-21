namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 觸發程序換手的繪圖執行緒失效來源。
/// </summary>
public enum RenderFailureTrigger {
    /// <summary>
    /// UI 執行緒擲出的例外被判定為 WPF 繪圖執行緒失效。
    /// </summary>
    Exception = 0,

    /// <summary>
    /// UI 執行緒連續一段清醒時間沒有回應。
    /// </summary>
    Unresponsive = 1
}
