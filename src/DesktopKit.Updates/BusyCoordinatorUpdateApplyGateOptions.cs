namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// <see cref="BusyCoordinatorUpdateApplyGate" /> 的選項，設定忙碌時是否等待，以及不可套用時顯示給使用者的原因文字。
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

    /// <summary>
    /// 取得或設定一個值，用以指出有作業進行中時，是否仍允許套用並等待作業結束。
    /// </summary>
    /// <value>
    /// 預設為 <see langword="false" />，忙碌時回報不可套用。為 <see langword="true" /> 時，協調器仍接受作業而忙碌中會回報可套用；
    /// 協調器已停止接受作業後仍依忙碌狀態判定。
    /// </value>
    /// <remarks>
    /// <para>
    /// 按下套用後，閘門等待進行中的作業結束，等待上限為 <see cref="DesktopKitUpdateOptions.ApplyGateTimeout" />；等待期間新的作業不會開始。
    /// </para>
    /// <para>
    /// 關閉時套用也依 <see cref="IUpdateApplyGate.GetAvailability" /> 判定，但不會等待作業結束：
    /// 此選項啟用且協調器仍接受作業時，即使有作業進行中也會直接套用。
    /// </para>
    /// </remarks>
    public bool WaitForBusyOperations { get; set; }
}
