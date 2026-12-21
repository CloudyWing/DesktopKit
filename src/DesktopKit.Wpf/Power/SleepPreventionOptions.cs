namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="SleepPreventionGuard" /> 的選項。
/// </summary>
public sealed class SleepPreventionOptions {
    /// <summary>
    /// 取得或設定要監視的作業鍵，必填且非空，以序數比較（區分大小寫）；任一鍵有作業進行中即阻止系統睡眠。
    /// </summary>
    public IReadOnlyCollection<string> Keys { get; set; } = [];

    /// <summary>
    /// 取得或設定一個值，用以指出阻止睡眠時是否同時保持螢幕開啟，預設為 <see langword="false" />（只阻止系統睡眠）。
    /// </summary>
    public bool KeepDisplayOn { get; set; }
}
