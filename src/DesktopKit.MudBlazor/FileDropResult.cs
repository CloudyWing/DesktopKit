using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// <see cref="FileDropZone" /> 一次拖放的處理結果。
/// </summary>
public sealed record FileDropResult {
    /// <summary>
    /// 取得接受的項目。
    /// </summary>
    public required IReadOnlyList<FileDropItem> Accepted { get; init; }

    /// <summary>
    /// 取得未接受的項目與原因。
    /// </summary>
    public required IReadOnlyList<FileDropRejection> Rejected { get; init; }
}
