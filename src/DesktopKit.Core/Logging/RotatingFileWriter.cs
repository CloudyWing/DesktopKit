using System.Text;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 以大小為準輪替的記錄檔寫入器。呼叫端負責序列化對同一個寫入器的呼叫。
/// </summary>
internal sealed class RotatingFileWriter {
    private readonly string filePath;
    private readonly long maxFileBytes;
    private readonly int retainedFileCount;
    private readonly Encoding encoding;

    public RotatingFileWriter(FileLoggerOptions options) {
        filePath = options.FilePath;
        maxFileBytes = options.MaxFileBytes;
        retainedFileCount = options.RetainedFileCount;
        encoding = options.Encoding;
    }

    // 輪替或附加遇到 I/O 與權限錯誤時不影響呼叫端：輪替失敗繼續附加，附加失敗只遺失該筆記錄。
    public void Append(string record) {
        try {
            int recordBytes = encoding.GetByteCount(record);
            string? directory = Path.GetDirectoryName(filePath);
            if (directory is not null) {
                Directory.CreateDirectory(directory);
            }

            FileInfo file = new(filePath);
            long length = file.Exists ? file.Length : 0;
            if (length > 0 && length + recordBytes > maxFileBytes) {
                Rotate();
            }

            File.AppendAllText(filePath, record, encoding);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            // 記錄失敗不得影響程式，下一筆記錄會重新嘗試。
        }
    }

    private void Rotate() {
        try {
            if (retainedFileCount == 0) {
                File.Delete(filePath);
                return;
            }

            File.Delete(RetainedPath(retainedFileCount));
            for (int index = retainedFileCount - 1; index >= 1; index--) {
                string source = RetainedPath(index);
                if (File.Exists(source)) {
                    File.Move(source, RetainedPath(index + 1), overwrite: true);
                }
            }

            File.Move(filePath, RetainedPath(1), overwrite: true);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            // 輪替失敗時繼續附加，檔案暫時超過上限，下一筆記錄會再次嘗試輪替。
        }
    }

    private string RetainedPath(int index) {
        return $"{filePath}.{index}";
    }
}
