namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 已知 WebView2 圖形例外的判定結果。
/// </summary>
internal enum GraphicsExceptionDecision {
    NotMatched,
    Excluded,
    StackMismatch,
    NotYetRendered,
    OverLimit,
    Swallow
}
