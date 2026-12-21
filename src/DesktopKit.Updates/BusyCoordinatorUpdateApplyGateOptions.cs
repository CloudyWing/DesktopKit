namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// <see cref="BusyCoordinatorUpdateApplyGate" /> 的選項，設定不可套用時顯示給使用者的原因文字。
/// </summary>
public sealed class BusyCoordinatorUpdateApplyGateOptions {
    /// <summary>
    /// 取得或設定有作業進行中而不可套用時的原因文字，指定時不得為空白。
    /// </summary>
    /// <value>預設為 <see langword="null" />，產生原因當下使用目前 UI 語系的內建文字；指定值時一律使用指定值，不隨語言切換。</value>
    public string? BusyReason { get; set; }

    /// <summary>
    /// 取得或設定應用程式正在關閉而不可套用時的原因文字，指定時不得為空白。
    /// </summary>
    /// <value>預設為 <see langword="null" />，產生原因當下使用目前 UI 語系的內建文字；指定值時一律使用指定值，不隨語言切換。</value>
    public string? ClosingReason { get; set; }
}
