namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 診斷資訊的一個欄位。
/// </summary>
public sealed record DiagnosticItem {
    /// <summary>
    /// 取得欄位名稱。
    /// </summary>
    public required string Label { get; init; }

    /// <summary>
    /// 取得欄位內容。
    /// </summary>
    public required string Value { get; init; }
}
