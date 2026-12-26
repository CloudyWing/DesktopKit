namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 一個未被接受的拖放項目。
/// </summary>
public sealed record FileDropRejection {
    /// <summary>
    /// 取得項目名稱，不含目錄部分。
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// 取得未被接受的原因。
    /// </summary>
    public required FileDropRejectionReason Reason { get; init; }
}
