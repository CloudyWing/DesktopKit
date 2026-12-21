namespace CloudyWing.DesktopKit.Wpf.Tests.Support;

/// <summary>
/// 讓測試以模擬時間驅動含等待與重試的非同步流程。
/// </summary>
internal static class FakeTimeExtensions {
    private static readonly TimeSpan FailureGuard = TimeSpan.FromSeconds(30);

    /// <summary>
    /// 被測程式每建立一個計時器，就把模擬時間推進該計時器的到期時間，直到工作完成。
    /// 只在計時器建立的訊號之後推進，因此不依賴延續動作的排程時機。失敗防護逾時只用於避免測試掛住，不影響推進的時機。
    /// </summary>
    internal static async Task AdvanceUntilCompletedAsync(this SignalingTimeProvider time, Task task) {
        using CancellationTokenSource guard = new(FailureGuard);
        while (!task.IsCompleted) {
            Task<TimeSpan> nextTimer = time.WaitForNextTimerAsync(guard.Token);
            Task finished = await Task.WhenAny(task, nextTimer);
            if (ReferenceEquals(finished, task)) {
                break;
            }

            time.Advance(await nextTimer);
        }

        await task;
    }
}
