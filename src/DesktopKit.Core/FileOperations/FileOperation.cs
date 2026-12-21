namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 單一檔案操作，以靜態方法建立。路徑一律正規化為完整路徑，且去除尾端的路徑分隔字元（根目錄除外）。
/// </summary>
public sealed record FileOperation {
    private FileOperation(FileOperationKind kind, string sourcePath, string? destinationPath) {
        Kind = kind;
        SourcePath = sourcePath;
        DestinationPath = destinationPath;
    }

    /// <summary>
    /// 取得操作種類。
    /// </summary>
    public FileOperationKind Kind { get; }

    /// <summary>
    /// 取得來源路徑；<see cref="FileOperationKind.CreateFolder" /> 時為要建立的資料夾。
    /// </summary>
    public string SourcePath { get; }

    /// <summary>
    /// 取得目的路徑；搬移與複製為完整目的路徑，重新命名為同資料夾下的新完整路徑，刪除與建立資料夾為 <see langword="null" />。
    /// </summary>
    public string? DestinationPath { get; }

    /// <summary>
    /// 建立搬移操作。
    /// </summary>
    /// <param name="sourcePath">來源的完整路徑。</param>
    /// <param name="destinationPath">目的的完整路徑，含檔名。</param>
    /// <returns>搬移操作。</returns>
    /// <exception cref="ArgumentException">任一路徑為空白或不是完整路徑。</exception>
    public static FileOperation Move(string sourcePath, string destinationPath) {
        return new FileOperation(FileOperationKind.Move, Normalize(sourcePath), Normalize(destinationPath));
    }

    /// <summary>
    /// 建立重新命名操作。
    /// </summary>
    /// <param name="path">要重新命名的完整路徑。</param>
    /// <param name="newName">新名稱，不含路徑。</param>
    /// <returns>重新命名操作。</returns>
    /// <exception cref="ArgumentException"><paramref name="path" /> 不是完整路徑，或 <paramref name="newName" /> 為空白、為 <c>.</c> 或 <c>..</c>、含路徑分隔字元或含檔名不允許的字元。</exception>
    public static FileOperation Rename(string path, string newName) {
        string source = Normalize(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        if (newName is "." or ".." || newName.IndexOfAny(['/', '\\']) >= 0 || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
            throw new ArgumentException("新名稱不可為 \".\" 或 \"..\"，也不可含路徑分隔字元或檔名不允許的字元。", nameof(newName));
        }

        string? directory = Path.GetDirectoryName(source);
        if (directory is null) {
            throw new ArgumentException("無法重新命名根目錄。", nameof(path));
        }

        return new FileOperation(FileOperationKind.Rename, source, Path.Combine(directory, newName));
    }

    /// <summary>
    /// 建立複製操作；來源是資料夾時遞迴複製。
    /// </summary>
    /// <param name="sourcePath">來源的完整路徑。</param>
    /// <param name="destinationPath">目的的完整路徑，含檔名。</param>
    /// <returns>複製操作。</returns>
    /// <exception cref="ArgumentException">任一路徑為空白或不是完整路徑。</exception>
    public static FileOperation Copy(string sourcePath, string destinationPath) {
        return new FileOperation(FileOperationKind.Copy, Normalize(sourcePath), Normalize(destinationPath));
    }

    /// <summary>
    /// 建立刪除操作，檔案或資料夾會送到資源回收筒。
    /// </summary>
    /// <param name="path">要刪除的完整路徑。</param>
    /// <returns>刪除操作。</returns>
    /// <exception cref="ArgumentException"><paramref name="path" /> 為空白或不是完整路徑。</exception>
    public static FileOperation Delete(string path) {
        return new FileOperation(FileOperationKind.Delete, Normalize(path), null);
    }

    /// <summary>
    /// 建立資料夾建立操作。
    /// </summary>
    /// <param name="path">要建立的資料夾完整路徑。</param>
    /// <returns>建立資料夾操作。</returns>
    /// <exception cref="ArgumentException"><paramref name="path" /> 為空白或不是完整路徑。</exception>
    public static FileOperation CreateFolder(string path) {
        return new FileOperation(FileOperationKind.CreateFolder, Normalize(path), null);
    }

    private static string Normalize(string path) {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path)) {
            throw new ArgumentException("路徑必須是完整路徑。", nameof(path));
        }

        // 去除尾端分隔字元，讓 C:\dir\ 與 C:\dir 得到同一個路徑；根目錄（如 C:\）維持不變。
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
}
