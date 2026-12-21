namespace CloudyWing.DesktopKit.Testing.Components;

/// <summary>
/// 在系統暫存目錄下建立獨立的測試用目錄，釋放時刪除。
/// </summary>
public sealed class TemporaryDirectory : IDisposable {
    private const string DefaultPrefix = "DesktopKit.Tests";
    private const int MaxDeleteAttempts = 3;
    private static readonly TimeSpan DeleteRetryInterval = TimeSpan.FromMilliseconds(100);

    private TemporaryDirectory(string path) {
        Path = path;
    }

    /// <summary>
    /// 取得目錄的完整路徑。
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// 在系統暫存目錄的 <c>&lt;前綴&gt;\&lt;Guid&gt;</c> 下建立目錄。
    /// </summary>
    /// <param name="prefix">前綴目錄名稱，為 <see langword="null" /> 時使用 DesktopKit.Tests。</param>
    /// <returns>已建立的暫存目錄。</returns>
    /// <exception cref="ArgumentException"><paramref name="prefix" /> 含有檔名不允許的字元、為空白，或為 <c>.</c> 或 <c>..</c> 時。</exception>
    public static TemporaryDirectory Create(string? prefix = null) {
        string name = prefix ?? DefaultPrefix;

        // . 與 .. 不含檔名不允許的字元，但會使目錄落在系統暫存目錄本身或其上層。
        if (string.IsNullOrWhiteSpace(name)
            || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0
            || name is "." or ".."
        ) {
            throw new ArgumentException("前綴不可為空白、不可為 . 或 ..，且不可含有檔名不允許的字元。", nameof(prefix));
        }

        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), name, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new TemporaryDirectory(path);
    }

    /// <summary>
    /// 刪除目錄。遇到 <see cref="IOException" /> 或 <see cref="UnauthorizedAccessException" /> 時最多重試 3 次，
    /// 仍失敗時放棄且不擲出例外。可重複呼叫。
    /// </summary>
    public void Dispose() {
        for (int attempt = 1; attempt <= MaxDeleteAttempts; attempt++) {
            try {
                if (Directory.Exists(Path)) {
                    Directory.Delete(Path, recursive: true);
                }

                return;
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                if (attempt < MaxDeleteAttempts) {
                    Thread.Sleep(DeleteRetryInterval);
                }
            }
        }
    }
}
