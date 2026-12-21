namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 等待啟動完成標記檔出現的結果。
/// </summary>
internal enum StartupMarkerWaitResult {
    Ready,
    Exited,
    TimedOut
}

/// <summary>
/// 輪詢等待啟動完成標記檔，同時監看受測處理序是否已結束。
/// </summary>
internal static class StartupMarkerWaiter {
    internal static StartupMarkerWaitResult Wait(
        string markerPath,
        Func<bool> hasExited,
        TimeSpan timeout,
        TimeSpan pollInterval,
        TimeProvider timeProvider
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(markerPath);
        ArgumentNullException.ThrowIfNull(hasExited);
        ArgumentNullException.ThrowIfNull(timeProvider);

        long start = timeProvider.GetTimestamp();
        while (true) {
            // 先檢查標記再檢查處理序，標記寫入後立即結束的 App 仍視為啟動完成。
            if (File.Exists(markerPath)) {
                return StartupMarkerWaitResult.Ready;
            }

            if (hasExited()) {
                // 標記可能在上一次檢查之後、處理序結束之前寫入，結束後再檢查一次。
                return File.Exists(markerPath)
                    ? StartupMarkerWaitResult.Ready
                    : StartupMarkerWaitResult.Exited;
            }

            if (timeProvider.GetElapsedTime(start) >= timeout) {
                return StartupMarkerWaitResult.TimedOut;
            }

            Task.Delay(pollInterval, timeProvider).GetAwaiter().GetResult();
        }
    }
}
