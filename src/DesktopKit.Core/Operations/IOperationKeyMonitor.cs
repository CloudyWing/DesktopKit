namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 觀察指定鍵的作業是否進行中的選用介面，由 <see cref="BusyCoordinator" /> 實作。
/// </summary>
/// <remarks>
/// <para>
/// 「進行中」的起點與 <see cref="IBusyCoordinator.ActiveOperationCount" /> 一致：作業登記成功即算，
/// 含等待同鍵序列化的作業；離開點是租約釋放，或登記失敗（例如被取消）而放棄。
/// 沒有鍵的作業與獨佔租約不屬於任何鍵。
/// </para>
/// <para>
/// <see cref="KeyActivityChanged" /> 不保證跨執行緒的送達順序，處理常式應讀取 <see cref="IsKeyActive" /> 取得最新狀態，
/// 不以事件累加。
/// </para>
/// </remarks>
public interface IOperationKeyMonitor {
    /// <summary>
    /// 在指定鍵的進行中作業數由 0 變為 1 以上，或由 1 以上變為 0 時發生。
    /// </summary>
    event EventHandler<OperationKeyActivityEventArgs>? KeyActivityChanged;

    /// <summary>
    /// 取得指定鍵目前是否有作業進行中。鍵以序數比較。
    /// </summary>
    /// <param name="key">作業的鍵。</param>
    /// <returns>若有作業進行中則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="key" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="key" /> 為空白。</exception>
    bool IsKeyActive(string key);
}
