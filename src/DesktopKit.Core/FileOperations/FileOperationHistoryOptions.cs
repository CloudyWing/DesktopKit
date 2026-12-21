namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 操作紀錄的保存設定。
/// </summary>
public sealed class FileOperationHistoryOptions {
    /// <summary>
    /// 取得或設定最多保留的群組數；超過時移除最舊的群組。
    /// </summary>
    /// <value>預設為 50，必須大於或等於 1。</value>
    public int MaxGroups { get; set; } = 50;

    /// <summary>
    /// 取得或設定群組的保存期限；建立時間早於此期限的群組會被移除。
    /// </summary>
    /// <value>預設為 30 天，必須大於 <see cref="TimeSpan.Zero" />。</value>
    public TimeSpan MaxAge { get; set; } = TimeSpan.FromDays(30);

    /// <summary>
    /// 取得或設定紀錄檔相對於使用者資料目錄的檔名。
    /// </summary>
    /// <value>預設為 <c>file-operations.json</c>。</value>
    public string JournalFileName { get; set; } = "file-operations.json";
}
