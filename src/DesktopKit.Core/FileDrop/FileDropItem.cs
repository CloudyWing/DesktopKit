namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 拖放進來、能取得完整路徑的項目。
/// </summary>
public sealed record FileDropItem {
    /// <summary>
    /// 取得檔案或資料夾的完整路徑。
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// 取得一個值，用以指出此項目是否為資料夾。
    /// </summary>
    public required bool IsFolder { get; init; }
}
