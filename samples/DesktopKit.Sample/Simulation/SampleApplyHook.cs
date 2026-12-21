using CloudyWing.DesktopKit.Updates;

namespace CloudyWing.DesktopKit.Sample.Simulation;

/// <summary>
/// 示範套用前 Hook，可切換成功或失敗。
/// </summary>
public sealed class SampleApplyHook : IUpdateApplyHook {
    /// <summary>
    /// 失敗時顯示的原因。
    /// </summary>
    public const string FailureReason = "尚有未儲存的資料（模擬）。";

    /// <summary>
    /// 取得或設定是否模擬為成功。
    /// </summary>
    public bool Succeeds { get; set; } = true;

    /// <inheritdoc />
    public ValueTask<UpdateHookResult> BeforeApplyAsync(CancellationToken cancellationToken) {
        return ValueTask.FromResult(Succeeds ? UpdateHookResult.Success : UpdateHookResult.Failure(FailureReason));
    }
}
