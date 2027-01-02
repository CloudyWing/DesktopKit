namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣圖示的選項。
/// </summary>
public sealed class TrayIconOptions {
    /// <summary>
    /// 取得或設定圖示的提示文字，必須設定。
    /// </summary>
    /// <value>超過 127 個字元（UTF-16）時顯示截短後的文字，不拆開代理配對。建立服務之後以 <see cref="TrayIconService.SetToolTip" /> 更換。</value>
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

    /// <summary>
    /// 取得選單中介於「開啟」與「結束」之間的自訂項目，依加入順序由上而下排列。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 「開啟」固定在最上方、「結束」固定在最下方，只能以 <see cref="OpenText" />、<see cref="ExitText" /> 改文字，不能隱藏或移動。
    /// 選單不會自動插入分隔線，需要時自行在首尾加入 <see cref="TrayMenuSeparator" />。
    /// </para>
    /// <para>
    /// 項目不可為 <see langword="null" />。建構 <see cref="TrayIconService" /> 之後，對此清單的增刪不影響選單；
    /// 項目執行個體的 <see cref="TrayMenuItem.Text" />、<see cref="TrayMenuItem.IsEnabled" />、<see cref="TrayMenuItem.IsChecked" />
    /// 與 <see cref="TrayMenuEntry.IsVisible" /> 修改則會反映在下一次開啟的選單。
    /// </para>
    /// </remarks>
    public IList<TrayMenuEntry> MenuItems { get; } = new List<TrayMenuEntry>();

    /// <summary>
    /// 取得或設定選單開啟前的同步掛鉤，App 可在其中更新 <see cref="MenuItems" /> 項目的文字、可否點選、勾選狀態與是否顯示。
    /// </summary>
    /// <value>
    /// 預設為 <see langword="null" />。在 UI 執行緒執行，執行完畢後才建立選單，所以在其中修改的內容於該次開啟即呈現；
    /// 擲出的例外不會被攔截，選單也不會開啟。
    /// </value>
    public Action? MenuOpening { get; set; }

    internal TrayIconOptions Snapshot() {
        if (MenuItems.Any(entry => entry is null)) {
            throw new ArgumentException("選單項目不可為 null。", "options.MenuItems");
        }

        TrayIconOptions snapshot = new() {
            ToolTip = ToolTip,
            IconUri = IconUri,
            OpenText = OpenText,
            ExitText = ExitText,
            MenuOpening = MenuOpening
        };
        foreach (TrayMenuEntry entry in MenuItems) {
            snapshot.MenuItems.Add(entry);
        }

        return snapshot;
    }
}
