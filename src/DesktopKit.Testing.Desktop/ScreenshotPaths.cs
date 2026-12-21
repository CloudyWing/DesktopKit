using System.Globalization;

namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 產生截圖檔案的完整路徑。
/// </summary>
internal static class ScreenshotPaths {
    internal static string Create(string directory, string name, DateTimeOffset timestamp) {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        char[] invalid = Path.GetInvalidFileNameChars();
        string safeName = string.Concat(name.Select(character => invalid.Contains(character) ? '_' : character));
        string stamp = timestamp.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        return Path.Combine(directory, $"{stamp}-{safeName}.png");
    }
}
