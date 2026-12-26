namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 一次拖放的內容。
/// </summary>
public sealed record FileDropData {
    /// <summary>
    /// 取得有完整路徑的項目，順序為來源提供的順序。
    /// </summary>
    public required IReadOnlyList<FileDropItem> Items { get; init; }

    /// <summary>
    /// 取得沒有磁碟路徑的項目名稱（例如從壓縮檔或電子郵件附件拖出的項目），不含目錄部分。
    /// </summary>
    public IReadOnlyList<string> UnresolvedNames { get; init; } = [];
}
