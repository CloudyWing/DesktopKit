namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 全域未處理例外攔截的選項。
/// </summary>
public sealed class GlobalExceptionOptions {
    /// <summary>
    /// 取得或設定決定 UI 執行緒例外處置方式的委派。為 <see langword="null" /> 時一律使用 <see cref="UiExceptionAction.ShowErrorAndExit" />。
    /// 只會對不是已知 WebView2 圖形例外的 UI 執行緒例外呼叫；委派擲出例外時視同 <see cref="UiExceptionAction.ShowErrorAndExit" />。
    /// 已交給 <see cref="RenderFailureHandler" /> 的繪圖執行緒失效例外不經過這個委派。
    /// </summary>
    public Func<Exception, UiExceptionAction>? UiExceptionHandler { get; set; }

    /// <summary>
    /// 取得或設定判定為 WPF 繪圖執行緒失效的 UI 執行緒例外所呼叫的委派。為 <see langword="null" /> 時與其他例外相同處置。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 繪圖執行緒失效是 HResult 為 0x88980406 的 <see cref="System.Runtime.InteropServices.COMException" />，
    /// 或從 <c>MediaContext.NotifyPartitionIsZombie</c> 擲出的例外；失效後同一程序無法恢復繪圖。
    /// 判定成立且委派不為 <see langword="null" /> 時，呼叫委派後事件標記為已處理，不經過 WebView2 圖形例外判定、
    /// <see cref="UiExceptionHandler" /> 與錯誤提示。
    /// </para>
    /// <para>
    /// 委派在 UI 執行緒呼叫，必須立即返回；錯誤提示後結束程式的流程已開始時不呼叫。委派擲出例外時改走一般處置。
    /// 使用 <c>DesktopApp</c> 時，入口預設把它設為繪圖失效換手的觸發。
    /// </para>
    /// </remarks>
    public Action<Exception>? RenderFailureHandler { get; set; }

    /// <summary>
    /// 取得或設定錯誤提示的標題。
    /// </summary>
    /// <value>預設為 <see langword="null" />，顯示提示當下使用目前 UI 語系的內建文字；指定值時一律使用指定值，不隨語言切換。</value>
    public string? ErrorTitle { get; set; }

    /// <summary>
    /// 取得或設定錯誤提示的內文。提示不會包含例外的細節。
    /// </summary>
    /// <value>預設為 <see langword="null" />，顯示提示當下使用目前 UI 語系的內建文字；指定值時一律使用指定值，不隨語言切換。</value>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// 取得或設定結束程式時使用的結束碼，預設為 1。
    /// </summary>
    public int ExitCode { get; set; } = 1;
}
