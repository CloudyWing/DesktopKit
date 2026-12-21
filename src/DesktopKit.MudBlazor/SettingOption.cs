namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 設定區塊中的一個選項。
/// </summary>
/// <typeparam name="TValue">選項值的型別。</typeparam>
public sealed record SettingOption<TValue> {
    /// <summary>
    /// 取得選取此選項時回報給 App 的值。
    /// </summary>
    public required TValue Value { get; init; }

    /// <summary>
    /// 取得選項顯示的文字。
    /// </summary>
    public required string Text { get; init; }
}
