namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 登記具名作業並對外提供作業清單、進度與單一作業取消的選用介面，由 <see cref="BusyCoordinator" /> 實作。
/// </summary>
/// <remarks>
/// <para>
/// 具名作業以 <see cref="BeginTrackedOperationAsync(string, TrackedOperationOptions?, CancellationToken)" /> 登記，計入
/// <see cref="IBusyCoordinator.ActiveOperationCount" />，同鍵序列化的規則與 <see cref="IBusyCoordinator.BeginOperationAsync(BusyOperationOptions?, CancellationToken)" /> 相同。
/// 只需要計入筆數的作業繼續使用 <see cref="IBusyCoordinator.BeginOperationAsync(BusyOperationOptions?, CancellationToken)" />，這類作業不會出現在追蹤清單。
/// </para>
/// <para>
/// 所有成員都可由任何執行緒呼叫。
/// </para>
/// </remarks>
public interface IOperationTracker {
    /// <summary>
    /// 在進行中作業數增減、追蹤項目加入或移除、進度回報或取消要求時觸發。
    /// </summary>
    /// <remarks>
    /// 事件不帶值，在內部鎖之外、狀態變更完成之後觸發，處理常式應讀取 <see cref="GetActivity" /> 取得最新狀態。
    /// 跨執行緒的送達順序不保證。處理常式擲出的例外會被攔截並記錄，不影響其他處理常式與呼叫端。
    /// </remarks>
    event EventHandler? ActivityChanged;

    /// <summary>
    /// 取得目前進行中作業的快照。
    /// </summary>
    /// <returns>含進行中作業總數（含未具名作業）與依登記先後排序的具名作業清單。</returns>
    OperationActivity GetActivity();

    /// <summary>
    /// 登記一個具名作業，取得租約。
    /// </summary>
    /// <remarks>
    /// 作業在登記時即加入追蹤清單，含等待同鍵序列化的期間。等待期間被 <see cref="TryCancel(Guid)" /> 或呼叫端權杖取消時，
    /// 作業會移出清單並擲出 <see cref="OperationCanceledException" />。
    /// </remarks>
    /// <param name="displayName">顯示給使用者的作業名稱。</param>
    /// <param name="options">登記選項；為 <see langword="null" /> 時使用預設值，不序列化。</param>
    /// <param name="cancellationToken">取消等待的權杖，租約的權杖也會連結它。</param>
    /// <returns>租約；釋放時作業結束，重複釋放無作用。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="displayName" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="displayName" /> 或 <see cref="TrackedOperationOptions.Key" /> 為空白字串。</exception>
    /// <exception cref="OperationCanceledException">已停止接受作業、等待期間被停止或取消，或 <paramref name="cancellationToken" /> 被取消。</exception>
    ValueTask<ITrackedOperation> BeginTrackedOperationAsync(string displayName, TrackedOperationOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 要求取消指定的具名作業，只影響該作業的租約權杖。
    /// </summary>
    /// <param name="operationId">作業的識別碼，取自 <see cref="ITrackedOperation.Id" /> 或 <see cref="TrackedOperationSnapshot.Id" />。</param>
    /// <returns>若作業仍在追蹤清單中則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    bool TryCancel(Guid operationId);
}
