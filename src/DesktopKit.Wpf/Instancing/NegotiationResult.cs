namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 協商的結果。
/// </summary>
/// <param name="Outcome">協商結果。</param>
/// <param name="InstanceLock"><see cref="SingleInstanceOutcome.Primary" /> 時持有的鎖；其他結果為 <see langword="null" />。</param>
/// <param name="ServerProcessId"><see cref="SingleInstanceOutcome.SignaledPrimary" /> 時接受通知的程序編號。</param>
internal readonly record struct NegotiationResult(
    SingleInstanceOutcome Outcome,
    ISingleInstanceLock? InstanceLock,
    int ServerProcessId
);
