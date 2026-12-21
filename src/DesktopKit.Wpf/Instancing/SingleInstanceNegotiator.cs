namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 協商哪一個程序是主要執行個體：先取得鎖，取不到就通知既有執行個體，並在逾時前重試。
/// </summary>
/// <remarks>
/// 重試涵蓋主要執行個體剛啟動、Pipe 尚未開始監聽的空窗期，第二個執行個體不會因此誤判失敗。
/// </remarks>
internal static class SingleInstanceNegotiator {
    internal static NegotiationResult Negotiate(
        Func<ISingleInstanceLock?> tryAcquire,
        Func<TimeSpan, SignalResult> trySignal,
        Action<TimeSpan> sleep,
        TimeSpan negotiationTimeout,
        TimeSpan attemptTimeout,
        TimeSpan retryInterval,
        TimeProvider timeProvider
    ) {
        ArgumentNullException.ThrowIfNull(tryAcquire);
        ArgumentNullException.ThrowIfNull(trySignal);
        ArgumentNullException.ThrowIfNull(sleep);
        ArgumentNullException.ThrowIfNull(timeProvider);

        long start = timeProvider.GetTimestamp();
        while (true) {
            ISingleInstanceLock? instanceLock = tryAcquire();
            if (instanceLock is not null) {
                return new NegotiationResult(SingleInstanceOutcome.Primary, instanceLock, 0);
            }

            // 總時間上限涵蓋最後一次嘗試與重試前的等待，單次等待與間隔都不超過剩餘時間。
            TimeSpan remaining = negotiationTimeout - timeProvider.GetElapsedTime(start);
            if (remaining <= TimeSpan.Zero) {
                return new NegotiationResult(SingleInstanceOutcome.TimedOut, null, 0);
            }

            SignalResult signal = trySignal(attemptTimeout < remaining ? attemptTimeout : remaining);
            if (signal.IsAccepted) {
                return new NegotiationResult(SingleInstanceOutcome.SignaledPrimary, null, signal.ServerProcessId);
            }

            remaining = negotiationTimeout - timeProvider.GetElapsedTime(start);
            if (remaining <= TimeSpan.Zero) {
                return new NegotiationResult(SingleInstanceOutcome.TimedOut, null, 0);
            }

            sleep(retryInterval < remaining ? retryInterval : remaining);
        }
    }
}
