using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 工作目錄修正步驟的選項。預設不修正（<see cref="WorkingDirectoryOptions.IsEnabled" /> 為 <see langword="false" />），與直接使用 <see cref="WorkingDirectoryGuard" /> 的行為相同。
/// </summary>
public sealed class WorkingDirectoryStepOptions : DesktopAppStepOptions<WorkingDirectoryOptions> {
    /// <summary>
    /// 取得或設定取代預設修正的委派，參數為已調整的選項。
    /// </summary>
    public Action<WorkingDirectoryOptions>? Replacement { get; set; }
}
