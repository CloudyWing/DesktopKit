namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 顯示設定變更後是否需要重建 WebView 的判斷結果。
/// </summary>
internal enum DisplayChangeVerdict {
    /// <summary>
    /// 螢幕配置沒變且畫面可呈現，不需要重建。
    /// </summary>
    Presentable,

    /// <summary>
    /// 目前配置或基準配置讀不到。
    /// </summary>
    ConfigurationUnknown,

    /// <summary>
    /// 目前配置與基準不同，可能仍在恢復中。
    /// </summary>
    ConfigurationChanged,

    /// <summary>
    /// 配置沒變，但控制項不存在、不可見，或緩衝區不可用或讀不到。
    /// </summary>
    NotPresentable
}
