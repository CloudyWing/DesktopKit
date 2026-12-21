namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 目前是否可套用更新的判斷結果。
/// </summary>
public sealed record UpdateApplyAvailability {
    /// <summary>
    /// 取得一個值，用以指出是否可套用。
    /// </summary>
    public required bool CanApply { get; init; }

    /// <summary>
    /// 取得不可套用時顯示給使用者的原因。
    /// </summary>
    /// <value>
    /// 沒有原因時為 <see langword="null" />。
    /// </value>
    public string? Reason { get; init; }
}

/// <summary>
/// 進入套用流程的結果。
/// </summary>
public sealed record UpdateApplyGateResult {
    private UpdateApplyGateResult(bool isGranted, IAsyncDisposable? lease, string? deniedReason) {
        IsGranted = isGranted;
        Lease = lease;
        DeniedReason = deniedReason;
    }

    /// <summary>
    /// 取得是否允許套用。
    /// </summary>
    public bool IsGranted { get; }

    /// <summary>
    /// 取得允許套用時持有的租約，套用流程結束後釋放，可為 <see langword="null" />。
    /// </summary>
    public IAsyncDisposable? Lease { get; }

    /// <summary>
    /// 取得拒絕時顯示給使用者的原因。
    /// </summary>
    public string? DeniedReason { get; }

    /// <summary>
    /// 建立允許套用的結果。
    /// </summary>
    /// <param name="lease">套用期間持有的租約。</param>
    /// <returns>閘門結果。</returns>
    public static UpdateApplyGateResult Granted(IAsyncDisposable? lease = null) {
        return new UpdateApplyGateResult(true, lease, null);
    }

    /// <summary>
    /// 建立拒絕套用的結果。
    /// </summary>
    /// <param name="reason">顯示給使用者的原因。</param>
    /// <returns>閘門結果。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reason" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="reason" /> 為空白。</exception>
    public static UpdateApplyGateResult Denied(string reason) {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new UpdateApplyGateResult(false, null, reason);
    }
}

/// <summary>
/// 由 App 實作的套用閘門，決定目前是否可以套用更新。
/// </summary>
/// <remarks>
/// 關閉時套用會在執行緒集區的執行緒上呼叫 <see cref="GetAvailability" />，實作不可依賴 UI 執行緒或其同步內容。
/// </remarks>
public interface IUpdateApplyGate {
    /// <summary>
    /// 立即判斷目前是否可套用，並在不可套用時給出原因。
    /// </summary>
    /// <returns>判斷結果。</returns>
    UpdateApplyAvailability GetAvailability();

    /// <summary>
    /// 可套用狀態改變時觸發。
    /// </summary>
    event EventHandler? AvailabilityChanged;

    /// <summary>
    /// 進入套用流程。實作可等待進行中的作業結束；取消權杖被取消時視為等待逾時。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>允許或拒絕的結果。</returns>
    ValueTask<UpdateApplyGateResult> EnterAsync(CancellationToken cancellationToken);
}
