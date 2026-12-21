namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 套用前 Hook 的執行結果。
/// </summary>
public sealed record UpdateHookResult {
    /// <summary>
    /// 取得代表成功的結果。
    /// </summary>
    public static UpdateHookResult Success { get; } = new() { IsSuccess = true };

    /// <summary>
    /// 取得一個值，用以指出是否成功。
    /// </summary>
    public required bool IsSuccess { get; init; }

    /// <summary>
    /// 取得失敗時顯示給使用者的原因。
    /// </summary>
    /// <value>預設為 <see langword="null" />。</value>
    public string? FailureReason { get; init; }

    /// <summary>
    /// 建立代表失敗的結果。
    /// </summary>
    /// <param name="reason">顯示給使用者的原因。</param>
    /// <returns>Hook 結果。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reason" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="reason" /> 為空白。</exception>
    public static UpdateHookResult Failure(string reason) {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new UpdateHookResult {
            IsSuccess = false,
            FailureReason = reason
        };
    }
}

/// <summary>
/// 由 App 實作的套用前 Hook，可在套用更新前執行準備作業，例如儲存狀態。
/// 多個 Hook 依註冊順序執行，任一個失敗即中止套用。
/// </summary>
/// <remarks>
/// Hook 可能在執行緒集區的執行緒上呼叫（關閉時套用一律如此），不可依賴 UI 執行緒或其同步內容。
/// 需要存取 UI 時請自行切換執行緒，內部的 <c>await</c> 建議使用 <c>ConfigureAwait(false)</c>。
/// </remarks>
public interface IUpdateApplyHook {
    /// <summary>
    /// 在套用更新前執行。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>執行結果。</returns>
    ValueTask<UpdateHookResult> BeforeApplyAsync(CancellationToken cancellationToken);
}
