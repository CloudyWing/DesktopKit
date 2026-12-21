namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新來源的種類。
/// </summary>
public enum UpdateSourceKind {
    /// <summary>
    /// GitHub Releases。
    /// </summary>
    GitHub,

    /// <summary>
    /// 自訂的 HTTPS feed。
    /// </summary>
    CustomFeed
}
