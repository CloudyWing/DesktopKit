namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 解析後採用的更新來源。
/// </summary>
public sealed record UpdateSourceSelection {
    /// <summary>
    /// 取得來源種類。
    /// </summary>
    public required UpdateSourceKind Kind { get; init; }

    /// <summary>
    /// 取得來源網址。
    /// </summary>
    public required Uri Location { get; init; }

    /// <summary>
    /// 取得用來比對兩個來源是否相同的鍵。
    /// </summary>
    internal string Key => $"{Kind}|{Location.AbsoluteUri}";
}
