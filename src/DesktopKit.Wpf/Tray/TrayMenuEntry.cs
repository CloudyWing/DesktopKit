namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣選單中自訂項目的共同基底，外部無法衍生。請使用 <see cref="TrayMenuItem" /> 或 <see cref="TrayMenuSeparator" />。
/// </summary>
public abstract class TrayMenuEntry {
    private protected TrayMenuEntry() {
    }

    /// <summary>
    /// 取得或設定一個值，用以指出項目是否顯示在選單中。
    /// </summary>
    /// <value>
    /// 預設為 <see langword="true" />。請在 UI 執行緒修改，修改於下一次開啟選單時呈現；
    /// 在 <see cref="TrayIconOptions.MenuOpening" /> 內修改時於當次開啟呈現。
    /// </value>
    /// <remarks>
    /// 因隱藏而相鄰的分隔線合併為一條，子選單的子項目全部隱藏時不顯示該子選單。
    /// </remarks>
    public bool IsVisible { get; set; } = true;
}
