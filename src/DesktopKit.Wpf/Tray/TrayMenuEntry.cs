namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣選單中自訂項目的共同基底，外部無法衍生。請使用 <see cref="TrayMenuItem" /> 或 <see cref="TrayMenuSeparator" />。
/// </summary>
public abstract class TrayMenuEntry {
    private protected TrayMenuEntry() {
    }
}
