namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣圖示的選項。
/// </summary>
public sealed class TrayIconOptions {
    /// <summary>
    /// 取得或設定圖示的提示文字，必須設定。
    /// </summary>
    public string ToolTip { get; set; } = "";

    /// <summary>
    /// 取得或設定圖示資源的 pack URI。為 <see langword="null" /> 時使用系統預設的應用程式圖示。
    /// </summary>
    public Uri? IconUri { get; set; }

    /// <summary>
    /// 取得或設定選單「開啟」項目的文字。
    /// </summary>
    /// <value>預設為 <see langword="null" />，每次開啟選單時顯示目前 UI 語系的內建文字；指定值時一律使用指定值，不隨語言切換。</value>
    public string? OpenText { get; set; }

    /// <summary>
    /// 取得或設定選單「結束」項目的文字。
    /// </summary>
    /// <value>預設為 <see langword="null" />，每次開啟選單時顯示目前 UI 語系的內建文字；指定值時一律使用指定值，不隨語言切換。</value>
    public string? ExitText { get; set; }
}
