namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 觀察協調器是否接受新作業有無變更的選用介面，由 <see cref="BusyCoordinator" /> 實作。
/// </summary>
/// <remarks>
/// <see cref="AcceptingChanged" /> 不保證跨執行緒的送達順序，處理常式應讀取 <see cref="IBusyCoordinator.IsAccepting" />
/// 取得最新狀態，不以事件累加。
/// </remarks>
public interface IAcceptingMonitor {
    /// <summary>
    /// 在 <see cref="IBusyCoordinator.IsAccepting" /> 於 <see langword="true" /> 與 <see langword="false" /> 之間轉換時發生。
    /// </summary>
    event EventHandler? AcceptingChanged;
}
