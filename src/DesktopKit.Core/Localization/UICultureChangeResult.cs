namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 表示 <see cref="IUICultureService.SetCultureAsync(System.Globalization.CultureInfo?, CancellationToken)" /> 的結果。
/// </summary>
public enum UICultureChangeResult {
    /// <summary>
    /// 已保存並套用新語言。
    /// </summary>
    Applied,

    /// <summary>
    /// 要求的語言與目前的選擇相同，沒有任何變更。
    /// </summary>
    Unchanged,

    /// <summary>
    /// 無法保存選擇，語言維持原狀。
    /// </summary>
    SaveFailed
}
