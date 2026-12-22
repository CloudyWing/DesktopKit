namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新服務，負責檢查、背景下載與套用更新，並提供狀態供畫面顯示。
/// </summary>
public interface IUpdateService {
    /// <summary>
    /// 取得目前的更新狀態。
    /// </summary>
    UpdateState State { get; }

    /// <summary>
    /// 更新狀態改變時觸發，可能在任何執行緒上。
    /// </summary>
    event EventHandler? StateChanged;

    /// <summary>
    /// 新版本下載完成，或檢查到先前已下載、等待重新啟動套用的版本時觸發。同一處理序內同一版本只觸發一次。
    /// </summary>
    event EventHandler<UpdateReadyEventArgs>? UpdateReady;

    /// <summary>
    /// 取得是否啟用自動檢查（啟動檢查與定時檢查）。
    /// </summary>
    bool IsAutoCheckEnabled { get; }

    /// <summary>
    /// 設定是否啟用自動檢查，並交由 <see cref="IUpdatePreferenceStore" /> 儲存。
    /// </summary>
    /// <param name="enabled">是否啟用。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>代表設定作業的工作。</returns>
    Task SetAutoCheckEnabledAsync(bool enabled, CancellationToken cancellationToken = default);

    /// <summary>
    /// 取得目前的下載方式。
    /// </summary>
    UpdateDownloadMode DownloadMode { get; }

    /// <summary>
    /// 設定下載方式，並交由 <see cref="IUpdatePreferenceStore" /> 儲存。只影響之後的檢查，不啟動也不中止進行中的下載。
    /// </summary>
    /// <param name="mode">下載方式。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>代表設定作業的工作。</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode" /> 不是已定義的 <see cref="UpdateDownloadMode" /> 值。</exception>
    Task SetDownloadModeAsync(UpdateDownloadMode mode, CancellationToken cancellationToken = default);

    /// <summary>
    /// 啟動更新服務：在背景檢查一次更新並依選項建立定時檢查。重複呼叫不會再次檢查。
    /// </summary>
    void Start();

    /// <summary>
    /// 手動檢查更新，不受「自動檢查更新」偏好影響。已有作業進行中時直接回傳目前狀態。
    /// 下載方式為 <see cref="UpdateDownloadMode.Manual" /> 時，檢查到新版本後停在 <see cref="UpdatePhase.Available" />，不下載；該版本已下載並等待重新啟動套用時，直接進入 <see cref="UpdatePhase.Ready" />。
    /// 就緒狀態下更新來源已改變時，捨棄已就緒的更新，之後沒有新版、檢查失敗或取消都不會回到原本的 <see cref="UpdatePhase.Ready" />。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>檢查結束後的狀態。</returns>
    Task<UpdateState> CheckAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 下載目前可用的新版本。只在 <see cref="UpdatePhase.Available" /> 階段有作用，其他階段或已有作業進行中時直接回傳目前狀態。
    /// </summary>
    /// <remarks>
    /// 下載前重新解析更新來源。來源與檢查時不同、來源無效或無法取得自訂來源時不下載，狀態改為 <see cref="UpdatePhase.Failed" />，
    /// <see cref="UpdateState.FailureKind" /> 為 <see cref="UpdateFailureKind.Download" />，需重新檢查更新後再下載。
    /// </remarks>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>下載結束後的狀態；使用者以 <see cref="CancelDownload" /> 取消時回到 <see cref="UpdatePhase.Available" />。</returns>
    Task<UpdateState> DownloadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 取消進行中的下載，狀態回到 <see cref="UpdatePhase.Available" /> 並保留版本與版本說明。
    /// </summary>
    /// <remarks>
    /// 回傳 <see langword="true" /> 只代表已送出取消要求，不保證下載會被取消。下載若恰好在取消生效之前完成，
    /// 狀態以完成為準（<see cref="UpdatePhase.Ready" />），不會回到 <see cref="UpdatePhase.Available" />。
    /// 呼叫端應以 <see cref="State" /> 或 <see cref="StateChanged" /> 判斷最終結果。
    /// </remarks>
    /// <returns>若有進行中的下載而已送出取消要求則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    bool CancelDownload();

    /// <summary>
    /// 略過目前可用的新版本，狀態回到 <see cref="UpdatePhase.UpToDate" />。只在 <see cref="UpdatePhase.Available" /> 階段有作用。
    /// </summary>
    /// <returns>若已略過而狀態回到 <see cref="UpdatePhase.UpToDate" /> 則為 <see langword="true" />；
    /// 不在 <see cref="UpdatePhase.Available" /> 階段，或檢查、下載進行中而沒有略過時為 <see langword="false" />。</returns>
    bool DismissAvailableUpdate();

    /// <summary>
    /// 立即取得目前是否可套用更新，供按鈕狀態使用。
    /// </summary>
    /// <returns>判斷結果。</returns>
    UpdateApplyAvailability GetApplyAvailability();

    /// <summary>
    /// 可套用狀態改變時觸發。
    /// </summary>
    event EventHandler? ApplyAvailabilityChanged;

    /// <summary>
    /// 套用已下載的更新並重新啟動。成功時處理序結束，不會回傳。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>未能開始套用時的原因。</returns>
    Task<UpdateApplyResult> ApplyAndRestartAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 在 App 關閉流程的最後一步呼叫，啟用 <see cref="DesktopKitUpdateOptions.ApplyUpdateOnExit" /> 時於關閉後套用已下載的更新。
    /// </summary>
    /// <remarks>
    /// 方法在執行緒集區上執行閘門判斷與 Hook，呼叫端可在 WPF 的 <c>OnExit</c> 內同步等待。
    /// 已有套用進行中時回傳 <see cref="UpdateApplyStatus.Skipped" />。
    /// </remarks>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>套用結果。</returns>
    Task<UpdateApplyResult> ApplyOnExitAsync(CancellationToken cancellationToken = default);
}
