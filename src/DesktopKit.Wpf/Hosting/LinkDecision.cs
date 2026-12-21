namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 外部連結判定的結果。
/// </summary>
internal enum LinkDecision {
    OpenInWebView,
    OpenExternally,
    CancelLoad
}
