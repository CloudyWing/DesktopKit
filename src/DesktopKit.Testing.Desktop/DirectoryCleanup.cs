namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 可重試的暫存目錄清理。受測處理序剛結束時，檔案控制代碼可能尚未釋放，立即刪除常會失敗。
/// </summary>
public static class DirectoryCleanup {
    private static readonly TimeSpan DefaultRetryInterval = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// 嘗試刪除目錄，發生 <see cref="IOException" /> 或 <see cref="UnauthorizedAccessException" /> 時重試。
    /// </summary>
    /// <param name="path">目錄路徑。</param>
    /// <param name="maxAttempts">最多嘗試的次數。</param>
    /// <param name="retryInterval">重試間隔；<see langword="null" /> 時為 500 毫秒。</param>
    /// <returns>目錄已不存在則為 <see langword="true" />；全部嘗試都失敗則為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentException"><paramref name="path" /> 為 <see langword="null" /> 或空白。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxAttempts" /> 小於 1，或 <paramref name="retryInterval" /> 為負。</exception>
    public static bool TryDelete(string path, int maxAttempts = 10, TimeSpan? retryInterval = null) {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
        TimeSpan interval = retryInterval ?? DefaultRetryInterval;
        ArgumentOutOfRangeException.ThrowIfLessThan(interval, TimeSpan.Zero, nameof(retryInterval));

        for (int attempt = 1; attempt <= maxAttempts; attempt++) {
            try {
                if (!Directory.Exists(path)) {
                    return true;
                }

                Directory.Delete(path, recursive: true);
                return true;
            } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                if (attempt == maxAttempts) {
                    return false;
                }

                Thread.Sleep(interval);
            }
        }

        return false;
    }
}
