namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 計時器相關 API 可接受的時間上限。
/// </summary>
internal static class TimerLimits {
    /// <summary>
    /// <see cref="System.Threading.Timer" />、<see cref="CancellationTokenSource" />、<see cref="Task.Delay(TimeSpan, TimeProvider)" />
    /// 與 <see cref="Task.WaitAsync(TimeSpan, TimeProvider)" /> 可接受的時間上限，為 <see cref="uint.MaxValue" /> - 1 毫秒（約 49.7 天）。
    /// 超過時這些 API 擲出 <see cref="ArgumentOutOfRangeException" />，因此選項在建立計時器之前就檢查。
    /// </summary>
    internal static readonly TimeSpan Max = TimeSpan.FromMilliseconds(uint.MaxValue - 1d);

    /// <summary>
    /// <see cref="Thread.Sleep(TimeSpan)" /> 可接受的時間上限，為 <see cref="int.MaxValue" /> 毫秒（約 24.8 天）。
    /// 超過時 <see cref="Thread.Sleep(TimeSpan)" /> 擲出 <see cref="ArgumentOutOfRangeException" />，因此最終交給它的選項在等待之前就檢查。
    /// </summary>
    internal static readonly TimeSpan SleepMax = TimeSpan.FromMilliseconds(int.MaxValue);
}
