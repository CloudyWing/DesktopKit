namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 選取資料夾對話框的選項。
/// </summary>
public sealed record FolderPickerOptions {
    /// <summary>
    /// 取得對話框標題；未設定時使用系統預設。
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// 取得初始資料夾；不存在時由實作忽略。
    /// </summary>
    public string? InitialDirectory { get; init; }
}
