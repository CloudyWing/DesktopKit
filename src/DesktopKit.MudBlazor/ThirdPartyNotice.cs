namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 一筆第三方套件的授權聲明，顯示於關於區塊的「授權與第三方聲明」。
/// </summary>
public sealed record ThirdPartyNotice {
    /// <summary>
    /// 取得套件名稱。
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// 取得套件版本。
    /// </summary>
    /// <value>
    /// 沒有版本資訊時為 <see langword="null" />。
    /// </value>
    public string? Version { get; init; }

    /// <summary>
    /// 取得授權名稱，例如 MIT。
    /// </summary>
    public required string License { get; init; }

    /// <summary>
    /// 取得授權聲明全文，顯示時保留換行。
    /// </summary>
    public required string NoticeText { get; init; }
}
