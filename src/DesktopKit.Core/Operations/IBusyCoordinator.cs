namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 協調進行中的作業與需要獨佔的動作（例如套用更新、關閉前等待），並對外提供忙碌狀態。
/// </summary>
/// <remarks>
/// <para>
/// 作業以 <see cref="BeginOperationAsync(BusyOperationOptions?, CancellationToken)" /> 登記，同鍵作業序列化，不同鍵並行。
/// 需要所有作業都不在進行時才能做的動作以 <see cref="AcquireExclusiveAsync(CancellationToken)" /> 取得獨佔。
/// 這個介面不帶任何業務命名，更新閘門、重建延後與關閉前等待等用法由 App 以轉接方式組合。
/// </para>
/// <para>
/// 所有成員都可由任何執行緒呼叫。
/// </para>
/// </remarks>
public interface IBusyCoordinator {
    /// <summary>
    /// 取得目前是否忙碌：有進行中的作業，或有獨佔保留（含排空等待中）。
    /// </summary>
    /// <remarks>
    /// 同步讀取、不擲例外，可由任何執行緒讀取。實作讀取狀態時會短暫取得內部鎖，不會等待作業結束。
    /// </remarks>
    bool IsBusy { get; }

    /// <summary>
    /// 取得進行中的作業數，含正在等待同鍵序列化的作業，不含獨佔租約。
    /// </summary>
    int ActiveOperationCount { get; }

    /// <summary>
    /// 取得是否接受新的作業：尚未呼叫 <see cref="StopAccepting(StopAcceptingOptions?)" />，或已呼叫 <see cref="ResumeAccepting" />。
    /// </summary>
    bool IsAccepting { get; }

    /// <summary>
    /// 在 <see cref="IsBusy" /> 於 <see langword="false" /> 與 <see langword="true" /> 之間轉換時觸發。
    /// </summary>
    /// <remarks>
    /// 事件不帶值，在內部鎖之外、狀態變更完成之後觸發，處理常式內可再讀取 <see cref="IsBusy" /> 或登記作業。
    /// 跨執行緒的送達順序不保證，處理常式可能收到與目前狀態相同的事件，因此一律讀取 <see cref="IsBusy" /> 取得最新狀態。
    /// 處理常式擲出的例外會被攔截並記錄，不影響其他處理常式與呼叫端。
    /// </remarks>
    event EventHandler? BusyChanged;

    /// <summary>
    /// 登記一個作業，取得租約。
    /// </summary>
    /// <remarks>
    /// <see cref="BusyOperationOptions.Key" /> 為 <see langword="null" />（或 <paramref name="options" /> 為 <see langword="null" />）時不限制並行；
    /// 非 <see langword="null" /> 時同鍵作業序列化（後到者等前者釋放），不同鍵並行，鍵以序數（ordinal）比較。
    /// 等待同鍵序列化期間作業即已計入 <see cref="ActiveOperationCount" />。
    /// 有獨佔保留（等待中或持有中）時，等到獨佔釋放才進入。
    /// </remarks>
    /// <param name="options">選項；不需要序列化時為 <see langword="null" />。</param>
    /// <param name="cancellationToken">取消等待的權杖，租約的權杖也會連結它。</param>
    /// <returns>租約；釋放時作業結束，重複釋放無作用。</returns>
    /// <exception cref="ArgumentException"><see cref="BusyOperationOptions.Key" /> 為空白字串。</exception>
    /// <exception cref="OperationCanceledException">已停止接受作業、等待期間被停止，或 <paramref name="cancellationToken" /> 被取消。</exception>
    ValueTask<IOperationLease> BeginOperationAsync(BusyOperationOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// 取得獨佔：等待前一個獨佔釋放，保留之後新的作業等待，再等進行中的作業全部結束。
    /// </summary>
    /// <remarks>
    /// 取得期間 <see cref="IsBusy" /> 為 <see langword="true" />，同一時間只有一個獨佔保留。
    /// 取消或停止造成的例外會放棄保留，被擋住的作業恢復進入。
    /// </remarks>
    /// <param name="cancellationToken">取消等待的權杖。</param>
    /// <returns>獨佔租約；釋放後新作業得以進入。</returns>
    /// <exception cref="OperationCanceledException">已停止接受作業、等待期間被停止，或 <paramref name="cancellationToken" /> 被取消。</exception>
    ValueTask<IAsyncDisposable> AcquireExclusiveAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 停止接受新的作業，並喚醒所有等待中的呼叫（它們會擲出 <see cref="OperationCanceledException" />）。
    /// </summary>
    /// <remarks>
    /// 可重複呼叫；先以 <see cref="StopAcceptingOptions.CancelActiveOperations" /> 為 <see langword="false" /> 停止、
    /// 之後再以 <see langword="true" />（或不傳入選項）呼叫時，會升級為取消進行中的作業。
    /// 已被取消的租約不會因 <see cref="ResumeAccepting" /> 而還原。
    /// </remarks>
    /// <param name="options">選項；為 <see langword="null" /> 時一併取消進行中作業租約的權杖。</param>
    void StopAccepting(StopAcceptingOptions? options = null);

    /// <summary>
    /// 恢復接受新的作業。之後登記的租約其權杖不是已取消；先前因停止而被取消的租約維持已取消。未曾停止時無作用。
    /// </summary>
    void ResumeAccepting();

    /// <summary>
    /// 等到進行中的作業數為 0。
    /// </summary>
    /// <remarks>
    /// 只計作業，不含獨佔租約，持有獨佔租約不阻擋閒置判定。已為 0 時立即完成；<see cref="StopAccepting(StopAcceptingOptions?)" /> 本身不使其完成。
    /// </remarks>
    /// <param name="cancellationToken">取消等待的權杖。</param>
    /// <returns>表示等待的工作。</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> 被取消。</exception>
    Task WaitForIdleAsync(CancellationToken cancellationToken = default);
}
