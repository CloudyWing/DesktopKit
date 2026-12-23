using System.IO;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 以暫存檔加搬移寫入供外部測試程序讀取的訊號檔，讀取端不會看到寫到一半的內容。
/// </summary>
internal static class AtomicSignalFile {
    /// <summary>
    /// 寫入檔案；目標已存在時覆寫。失敗時擲出例外，由呼叫端決定如何記錄。
    /// </summary>
    internal static void Write(string path, byte[] content) {
        string temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try {
            using (FileStream stream = new(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.WriteThrough
            )) {
                stream.Write(content);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, path, overwrite: true);
        } finally {
            TryDeleteTemporary(temporaryPath);
        }
    }

    private static void TryDeleteTemporary(string path) {
        try {
            if (File.Exists(path)) {
                File.Delete(path);
            }
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            // 暫存檔刪除失敗不影響訊號檔，忽略。
        }
    }
}
