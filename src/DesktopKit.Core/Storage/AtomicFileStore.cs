using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 在根目錄內以原子方式讀寫檔案，只收發位元組，序列化由呼叫端處理。
/// </summary>
/// <remarks>
/// <para>
/// 寫入時先把內容寫進同目錄的暫存檔並強制寫到磁碟，再取代目標檔，因此目標檔不會是寫到一半的內容。
/// 同一個 <see cref="AtomicFileStore" /> 執行個體內的讀寫以閘門序列化；不同執行個體或不同處理序同時寫同一個檔案時不提供保證，可能遺失更新。
/// </para>
/// <para>
/// <see cref="Read(string)" /> 在寫入進行中會同步等待閘門，在 UI 執行緒呼叫時可能短暫阻塞。
/// 處理序被強制終止時，殘留的暫存檔（副檔名 <c>.tmp</c>）不會被讀取，也不會被自動清理。
/// </para>
/// <para>
/// 以 <see cref="UserDataDirectory" /> 建立且啟用 <see cref="UserDataDirectoryOptions.RestrictToCurrentUser" /> 時，
/// 每次寫入都會確認資料目錄的存取控制仍只允許目前使用者：建立暫存檔之前不符時重新套用限制，
/// 建立暫存檔之後（寫入內容之前）不符時刪除暫存檔並擲出 <see cref="UnauthorizedAccessException" />，不會把內容寫進權限較寬的目錄。
/// 只確認資料目錄本身，不逐一檢查其下已存在的子目錄與檔案。
/// </para>
/// <para>
/// <see cref="AtomicWriteOptions.CreateOnly" /> 讓寫入只在目標檔不存在時成立，目標檔已存在時回傳
/// <see cref="AtomicWriteStatus.Conflict" />。<see cref="AtomicWriteOptions.BackupRelativePath" /> 讓取代原檔時
/// 同時把寫入前的檔案保留為備份，備份只有前一版。兩個選項互斥，兩者都未設定時行為與未傳入選項相同。
/// </para>
/// </remarks>
public sealed partial class AtomicFileStore {
    private readonly string rootDirectory;
    private readonly string rootPrefix;
    private readonly StringComparison pathComparison;
    private readonly UserDataDirectory? userDataDirectory;
    private readonly ILogger<AtomicFileStore> logger;
    private readonly Action<string>? beforeCommit;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly AsyncLocal<ValidationScope?> activeValidation = new();
    private bool userDataDirectoryEnsured;

    /// <summary>
    /// 初始化檔案儲存體，建構時不做任何 I/O。
    /// </summary>
    /// <param name="rootDirectory">根目錄；所有相對路徑都必須位於其中。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentException"><paramref name="rootDirectory" /> 為空白。</exception>
    public AtomicFileStore(string rootDirectory, ILogger<AtomicFileStore>? logger = null)
        : this(rootDirectory, logger, null) {
    }

    /// <summary>
    /// 以使用者資料目錄初始化檔案儲存體。目錄在第一次寫入前才建立，並套用其選用的存取限制。
    /// </summary>
    /// <param name="directory">使用者資料目錄。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentNullException"><paramref name="directory" /> 為 <see langword="null" />。</exception>
    public AtomicFileStore(UserDataDirectory directory, ILogger<AtomicFileStore>? logger = null)
        : this(GetFullPath(directory), logger, null) {
        userDataDirectory = directory;
    }

    internal AtomicFileStore(string rootDirectory, ILogger<AtomicFileStore>? logger, Action<string>? beforeCommit) {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);

        this.rootDirectory = Path.GetFullPath(rootDirectory);
        rootPrefix = ComputeRootPrefix(this.rootDirectory);
        pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        this.logger = logger ?? NullLogger<AtomicFileStore>.Instance;
        this.beforeCommit = beforeCommit;
    }

    /// <summary>
    /// 計算內容的 SHA-256 雜湊。
    /// </summary>
    /// <param name="content">內容。</param>
    /// <returns>大寫十六進位字串。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="content" /> 為 <see langword="null" />。</exception>
    public static string ComputeSha256(byte[] content) {
        ArgumentNullException.ThrowIfNull(content);
        return Convert.ToHexString(SHA256.HashData(content));
    }

    /// <summary>
    /// 同步讀取檔案，供同步載入的呼叫端使用。
    /// </summary>
    /// <param name="relativePath">相對於根目錄的路徑。</param>
    /// <returns>讀取結果；檔案不存在時 <see cref="FileReadResult.Exists" /> 為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentException"><paramref name="relativePath" /> 為空白、為絕對路徑或不在根目錄內。</exception>
    /// <exception cref="IOException">檔案被鎖定或發生其他 I/O 錯誤。</exception>
    /// <exception cref="UnauthorizedAccessException">沒有讀取權限。</exception>
    /// <exception cref="InvalidOperationException">在同一個執行個體的 <see cref="AtomicWriteOptions.Validate" /> 回呼內呼叫。</exception>
    public FileReadResult Read(string relativePath) {
        ThrowIfReentered();
        string fullPath = ResolvePath(relativePath);

        gate.Wait();
        try {
            return ToReadResult(TryReadAllBytes(fullPath));
        } finally {
            gate.Release();
        }
    }

    /// <summary>
    /// 非同步讀取檔案。
    /// </summary>
    /// <param name="relativePath">相對於根目錄的路徑。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>讀取結果；檔案不存在時 <see cref="FileReadResult.Exists" /> 為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentException"><paramref name="relativePath" /> 為空白、為絕對路徑或不在根目錄內。</exception>
    /// <exception cref="IOException">檔案被鎖定或發生其他 I/O 錯誤。</exception>
    /// <exception cref="UnauthorizedAccessException">沒有讀取權限。</exception>
    /// <exception cref="OperationCanceledException">呼叫端取消。</exception>
    /// <exception cref="InvalidOperationException">在同一個執行個體的 <see cref="AtomicWriteOptions.Validate" /> 回呼內呼叫。</exception>
    public async Task<FileReadResult> ReadAsync(string relativePath, CancellationToken cancellationToken = default) {
        ThrowIfReentered();
        string fullPath = ResolvePath(relativePath);

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            return ToReadResult(await TryReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false));
        } finally {
            gate.Release();
        }
    }

    /// <summary>
    /// 以暫存檔原子寫入檔案，可選擇檢查衝突與驗證內容。
    /// </summary>
    /// <param name="relativePath">相對於根目錄的路徑；父目錄不存在時會建立。</param>
    /// <param name="content">要寫入的內容。</param>
    /// <param name="options">選用設定；未傳入時不檢查衝突也不驗證。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>寫入結果；衝突與驗證失敗不擲例外，目標檔維持原內容。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="content" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="relativePath" /> 為空白、為絕對路徑或不在根目錄內；
    /// <see cref="AtomicWriteOptions.CreateOnly" /> 與 <see cref="AtomicWriteOptions.ExpectedSha256" /> 或
    /// <see cref="AtomicWriteOptions.BackupRelativePath" /> 同時設定；
    /// <see cref="AtomicWriteOptions.BackupRelativePath" /> 為空白、為絕對路徑、不在根目錄內或等於目標檔。
    /// 這些情形都在任何 I/O 之前擲出。
    /// </exception>
    /// <exception cref="IOException">
    /// 磁碟、鎖定或其他 I/O 錯誤；例外原樣擲出，並嘗試刪除暫存檔，刪除失敗時只記錄，暫存檔可能殘留。未設定 <see cref="AtomicWriteOptions.BackupRelativePath" /> 時目標檔維持原內容；
    /// 設定備份路徑而取代原檔時 <see cref="File.Replace(string, string, string?, bool)" /> 部分失敗，目標檔與備份檔的最終狀態依作業系統而定，不保證維持原樣。
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">
    /// 沒有寫入權限；或以啟用 <see cref="UserDataDirectoryOptions.RestrictToCurrentUser" /> 的 <see cref="UserDataDirectory" /> 建立，
    /// 而建立暫存檔之後資料目錄的存取控制不再只允許目前使用者，此時暫存檔已刪除、內容未寫入。
    /// </exception>
    /// <exception cref="OperationCanceledException">呼叫端取消；嘗試刪除暫存檔（刪除失敗時只記錄，暫存檔可能殘留），目標檔維持原內容。</exception>
    /// <exception cref="InvalidOperationException">在同一個執行個體的 <see cref="AtomicWriteOptions.Validate" /> 回呼內呼叫。</exception>
    public async Task<AtomicWriteResult> WriteAsync(
        string relativePath,
        byte[] content,
        AtomicWriteOptions? options = null,
        CancellationToken cancellationToken = default
    ) {
        ThrowIfReentered();
        ArgumentNullException.ThrowIfNull(content);
        string fullPath = ResolvePath(relativePath);
        string? backupPath = ResolveBackupPath(fullPath, options);
        bool createOnly = options?.CreateOnly ?? false;
        cancellationToken.ThrowIfCancellationRequested();

        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        string? temporaryPath = null;
        try {
            EnsureDirectories(fullPath);

            if (createOnly) {
                byte[]? existing = await TryReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false);
                if (existing is not null) {
                    return new AtomicWriteResult { Status = AtomicWriteStatus.Conflict, Sha256 = ComputeSha256(existing) };
                }
            }

            if (options?.ExpectedSha256 is { } expectedSha256) {
                byte[]? current = await TryReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false);
                string? currentSha256 = current is null ? null : ComputeSha256(current);
                if (currentSha256 is null || !string.Equals(currentSha256, expectedSha256, StringComparison.OrdinalIgnoreCase)) {
                    return new AtomicWriteResult { Status = AtomicWriteStatus.Conflict, Sha256 = currentSha256 };
                }
            }

            if (options?.Validate is { } validate && !InvokeValidate(validate, content)) {
                return new AtomicWriteResult { Status = AtomicWriteStatus.ValidationFailed };
            }

            temporaryPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
            FileStream stream = new(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough
            );
            await using (stream.ConfigureAwait(false)) {
                // 暫存檔此時是空的。在寫入內容之前再確認一次目錄權限，涵蓋存在檢查之後目錄被取代的情形。
                VerifyDirectoryRestriction();
                await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            beforeCommit?.Invoke(temporaryPath);

            if (createOnly) {
                // 衝突檢查之後才被其他處理序建立的目標檔，在這裡以 IOException 呈現，映射為衝突。
                try {
                    File.Move(temporaryPath, fullPath, overwrite: false);
                } catch (IOException) when (File.Exists(fullPath)) {
                    DeleteTemporaryFile(temporaryPath);
                    temporaryPath = null;
                    return new AtomicWriteResult { Status = AtomicWriteStatus.Conflict, Sha256 = TryComputeSha256(fullPath) };
                }
            } else if (File.Exists(fullPath)) {
                if (backupPath is not null && Path.GetDirectoryName(backupPath) is { } backupDirectory) {
                    Directory.CreateDirectory(backupDirectory);
                }

                File.Replace(temporaryPath, fullPath, backupPath, ignoreMetadataErrors: true);
            } else {
                File.Move(temporaryPath, fullPath);
            }

            temporaryPath = null;
            return new AtomicWriteResult { Status = AtomicWriteStatus.Saved, Sha256 = ComputeSha256(content) };
        } catch {
            DeleteTemporaryFile(temporaryPath);
            throw;
        } finally {
            gate.Release();
        }
    }

    // 根目錄本身已以分隔符結尾（例如磁碟根目錄）時不再附加，避免前綴與正規化後的子路徑不符。
    internal static string ComputeRootPrefix(string fullRootDirectory) {
        return Path.EndsInDirectorySeparator(fullRootDirectory)
            ? fullRootDirectory
            : fullRootDirectory + Path.DirectorySeparatorChar;
    }

    private static string GetFullPath(UserDataDirectory directory) {
        ArgumentNullException.ThrowIfNull(directory);
        return directory.FullPath;
    }

    private static FileReadResult ToReadResult(byte[]? content) {
        return content is null
            ? new FileReadResult { Exists = false, Content = [] }
            : new FileReadResult { Exists = true, Content = content, Sha256 = ComputeSha256(content) };
    }

    private static byte[]? TryReadAllBytes(string fullPath) {
        try {
            return File.ReadAllBytes(fullPath);
        } catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException) {
            return null;
        }
    }

    private static async Task<byte[]?> TryReadAllBytesAsync(string fullPath, CancellationToken cancellationToken) {
        try {
            return await File.ReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false);
        } catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException) {
            return null;
        }
    }

    /// <summary>
    /// 以與讀寫相同的規則驗證相對路徑，不做任何 I/O。
    /// </summary>
    /// <param name="relativePath">相對於根目錄的路徑。</param>
    /// <returns>正規化後的完整路徑。</returns>
    /// <exception cref="ArgumentException"><paramref name="relativePath" /> 為空白、為絕對路徑、不在根目錄內或等於根目錄。</exception>
    internal string ResolveRelativePath(string relativePath) {
        return ResolvePath(relativePath);
    }

    private static string? TryComputeSha256(string fullPath) {
        try {
            return ComputeSha256(File.ReadAllBytes(fullPath));
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return null;
        }
    }

    private string? ResolveBackupPath(string fullPath, AtomicWriteOptions? options) {
        if (options is null) {
            return null;
        }

        if (options.CreateOnly && options.ExpectedSha256 is not null) {
            throw new ArgumentException("只在檔案不存在時寫入，不能同時指定預期的檔案雜湊。", nameof(options));
        }

        if (options.BackupRelativePath is null) {
            return null;
        }

        if (options.CreateOnly) {
            throw new ArgumentException("只在檔案不存在時寫入，沒有前一版可備份，不能同時指定備份路徑。", nameof(options));
        }

        string backupPath = ResolvePath(options.BackupRelativePath);
        if (string.Equals(backupPath, fullPath, pathComparison)) {
            throw new ArgumentException("備份路徑不可等於目標檔。", nameof(options));
        }

        return backupPath;
    }

    private string ResolvePath(string relativePath) {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        if (Path.IsPathRooted(relativePath)) {
            throw new ArgumentException("路徑必須是相對於根目錄的相對路徑。", nameof(relativePath));
        }

        string fullPath = Path.GetFullPath(Path.Combine(rootDirectory, relativePath));
        // 正規化後等於根目錄本身（例如「.」或「sub/..」）不是檔案路徑；磁碟根目錄的前綴與根目錄相同，需要另外排除。
        if (!fullPath.StartsWith(rootPrefix, pathComparison) || fullPath.Length <= rootPrefix.Length) {
            throw new ArgumentException("路徑必須位於根目錄內，且不可是根目錄本身。", nameof(relativePath));
        }

        return fullPath;
    }

    private void EnsureDirectories(string fullPath) {
        // 資料目錄在寫入前不存在（含建立後又被清除）時一律交給 EnsureCreated，重新套用選用的存取限制，
        // 不以 Directory.CreateDirectory 建立而沿用父目錄的權限。旗標只在建立成功後記錄，
        // 權限設定失敗的例外不會被吞掉，下次寫入會重試。
        // 已建立過的目錄每次寫入前仍確認存取限制，被放寬（例如被取代為繼承權限的目錄）時重新套用，與首次寫入既有目錄的處理一致。
        if (userDataDirectory is not null) {
            if (!Directory.Exists(userDataDirectory.FullPath)) {
                userDataDirectoryEnsured = false;
            }

            if (!userDataDirectoryEnsured || !userDataDirectory.IsRestrictionIntact()) {
                userDataDirectory.EnsureCreated();
                userDataDirectoryEnsured = true;
            }
        }

        string? parent = Path.GetDirectoryName(fullPath);
        if (parent is not null) {
            Directory.CreateDirectory(parent);
        }
    }

    private void VerifyDirectoryRestriction() {
        if (userDataDirectory is not null && !userDataDirectory.IsRestrictionIntact()) {
            throw new UnauthorizedAccessException("資料目錄的存取控制不再只允許目前使用者，已放棄寫入。");
        }
    }

    // Validate 在持有閘門時執行，在回呼內再進入同一個執行個體會永久等待閘門。
    // 以 AsyncLocal 標記回呼的執行脈絡（含回呼啟動的工作），讓重入改為立即擲出例外；
    // 標記物件在回呼結束時失效，回呼啟動而之後才執行的工作不會被誤判。
    private bool InvokeValidate(Func<byte[], bool> validate, byte[] content) {
        ValidationScope scope = new();
        activeValidation.Value = scope;
        try {
            return validate(content);
        } finally {
            scope.IsActive = false;
            activeValidation.Value = null;
        }
    }

    private void ThrowIfReentered() {
        if (activeValidation.Value is { IsActive: true }) {
            throw new InvalidOperationException(
                "不可在 AtomicWriteOptions.Validate 回呼內呼叫同一個 AtomicFileStore 的讀寫方法。需要其他檔案的內容時，請在寫入之前先讀取。"
            );
        }
    }

    private void DeleteTemporaryFile(string? temporaryPath) {
        if (temporaryPath is null) {
            return;
        }

        try {
            File.Delete(temporaryPath);
        } catch (Exception exception) {
            LogTemporaryFileDeleteFailed(exception, temporaryPath);
        }
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "刪除暫存檔失敗：{Path}")]
    private partial void LogTemporaryFileDeleteFailed(Exception exception, string path);

    private sealed class ValidationScope {
        public volatile bool IsActive = true;
    }
}
