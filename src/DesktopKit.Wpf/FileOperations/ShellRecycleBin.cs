using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 Windows Shell 的 <c>IFileOperation</c> 實作資源回收筒，刪除後可以用回傳的權杖還原。
/// </summary>
/// <remarks>
/// 項目無法放入資源回收筒時，由 Windows 先顯示永久刪除確認：使用者確認後回傳 <see cref="RecycleStatus.PermanentlyDeleted" />，
/// 取消時回傳 <see cref="RecycleStatus.Cancelled" /> 且項目不變。
/// 還原時不直接搬到原名稱，先搬到原資料夾下的暫存名稱再改回原名稱，因此不會覆寫原路徑上後來出現的項目；
/// 改回原名稱失敗時（例如原路徑在檢查之後被占用），項目重新送回資源回收筒，並在結果帶回新的權杖。
/// 權杖是 Shell 項目識別碼的 Base64，保存後可由新的執行個體還原，但仍須資源回收筒中的項目存在。
/// </remarks>
public sealed partial class ShellRecycleBin : IRecycleBin {
    private const int HResultFileNotFound = unchecked((int)0x80070002);
    private const int HResultPathNotFound = unchecked((int)0x80070003);

    private readonly StaThreadRunner runner = new();
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="ShellRecycleBin" /> 類別的新執行個體。
    /// </summary>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    public ShellRecycleBin(ILogger<ShellRecycleBin>? logger = null) {
        this.logger = logger ?? NullLogger<ShellRecycleBin>.Instance;
    }

    /// <inheritdoc />
    public bool IsSupported => OperatingSystem.IsWindows();

    // 供測試在項目搬到暫存名稱之後、改回原名稱之前插入動作（參數為原路徑），模擬檢查之後才發生的競態。
    internal Action<string>? BeforeRenameForTesting { get; set; }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="path" /> 為空白。</exception>
    public async Task<RecycleResult> RecycleAsync(string path, CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        nint owner = await GetOwnerHandleAsync().ConfigureAwait(false);
        try {
            ShellFileOperationInterop.ShellDeleteOutcome outcome = await runner
                .RunAsync(() => ShellFileOperationInterop.Delete(path, owner), cancellationToken)
                .ConfigureAwait(false);

            if (outcome.Aborted) {
                return new RecycleResult { Status = RecycleStatus.Cancelled };
            }

            if (outcome.DeleteResult < 0) {
                LogRecycleFailed(path, outcome.DeleteResult);
                return new RecycleResult { Status = RecycleStatus.Failed };
            }

            return outcome.Token is null
                ? new RecycleResult { Status = RecycleStatus.PermanentlyDeleted }
                : new RecycleResult { Status = RecycleStatus.Recycled, Token = outcome.Token };
        } catch (Exception exception) when (IsShellFailure(exception)) {
            LogRecycleException(exception, path);
            return new RecycleResult { Status = RecycleStatus.Failed };
        }
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="token" /> 或 <paramref name="originalPath" /> 為空白。</exception>
    public async Task<RecycleRestoreOutcome> RestoreAsync(string token, string originalPath, CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalPath);

        // 帶尾端分隔字元的資料夾路徑會使 GetFileName 為空字串而還原失敗，與經服務呼叫時的正規化結果一致。
        originalPath = Path.TrimEndingDirectorySeparator(originalPath);

        byte[] pidl;
        try {
            pidl = Convert.FromBase64String(token);
        } catch (FormatException) {
            return new RecycleRestoreOutcome { Status = RecycleRestoreResult.NotFound };
        }

        // 傳給 Shell 的識別碼必須是以 cb 為 0 結尾的完整 ITEMIDLIST，否則 Shell 會讀到緩衝區之外。
        if (!IsValidItemIdList(pidl)) {
            return new RecycleRestoreOutcome { Status = RecycleRestoreResult.NotFound };
        }

        if (PathExists(originalPath)) {
            return new RecycleRestoreOutcome { Status = RecycleRestoreResult.OriginalPathOccupied };
        }

        string? folder = Path.GetDirectoryName(originalPath);
        if (folder is null || !Directory.Exists(folder)) {
            return new RecycleRestoreOutcome { Status = RecycleRestoreResult.Failed };
        }

        nint owner = await GetOwnerHandleAsync().ConfigureAwait(false);
        string temporaryName = $"{Path.GetFileName(originalPath)}.dkrestore-{Guid.NewGuid():N}";
        string temporaryPath = Path.Combine(folder, temporaryName);

        int moveResult;
        try {
            moveResult = await runner
                .RunAsync(() => ShellFileOperationInterop.MoveFromRecycleBin(pidl, folder, temporaryName, owner), cancellationToken)
                .ConfigureAwait(false);
        } catch (Exception exception) when (IsShellFailure(exception)) {
            // 權杖指向的項目已不在資源回收筒（例如被使用者清空）時，CLR 會把 Shell 的 HRESULT 轉成例外。
            LogRestoreException(exception, originalPath);
            return new RecycleRestoreOutcome { Status = ClassifyRestoreException(exception) };
        }

        if (moveResult < 0 || !PathExists(temporaryPath)) {
            LogRestoreMoveFailed(originalPath, moveResult);
            RecycleRestoreResult status = moveResult is HResultFileNotFound or HResultPathNotFound
                ? RecycleRestoreResult.NotFound
                : RecycleRestoreResult.Failed;
            return new RecycleRestoreOutcome { Status = status };
        }

        try {
            BeforeRenameForTesting?.Invoke(originalPath);
            if (File.Exists(temporaryPath)) {
                File.Move(temporaryPath, originalPath, false);
            } else {
                Directory.Move(temporaryPath, originalPath);
            }

            return new RecycleRestoreOutcome { Status = RecycleRestoreResult.Restored };
        } catch (IOException exception) when (PathExists(originalPath)) {
            // 搬移前的檢查之後原路徑才出現其他項目：不覆寫，把項目送回資源回收筒。
            LogRestoreOccupied(exception, originalPath, temporaryPath);
            return await SendBackAsync(RecycleRestoreResult.OriginalPathOccupied, originalPath, temporaryPath, owner)
                .ConfigureAwait(false);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            LogRestoreRenameFailed(exception, originalPath, temporaryPath);
            return await SendBackAsync(RecycleRestoreResult.Failed, originalPath, temporaryPath, owner)
                .ConfigureAwait(false);
        }
    }

    // 暫存名稱的項目放不回原路徑時送回資源回收筒，並帶回新權杖，讓紀錄之後仍可還原。
    // 送回失敗時項目留在暫存名稱，回傳 Failed 且不帶權杖；使用者在送回時確認永久刪除時項目已不存在，回傳 NotFound。
    private async Task<RecycleRestoreOutcome> SendBackAsync(
        RecycleRestoreResult status,
        string originalPath,
        string temporaryPath,
        nint owner
    ) {
        ShellFileOperationInterop.ShellDeleteOutcome outcome;
        try {
            outcome = await runner
                .RunAsync(() => ShellFileOperationInterop.Delete(temporaryPath, owner), CancellationToken.None)
                .ConfigureAwait(false);
        } catch (Exception exception) when (IsShellFailure(exception)) {
            LogRestoreSendBackException(exception, originalPath, temporaryPath);
            return new RecycleRestoreOutcome { Status = RecycleRestoreResult.Failed };
        }

        RecycleRestoreOutcome result = ClassifySendBack(status, outcome);
        if (result.Token is not null) {
            LogRestoreSentBack(originalPath, temporaryPath);
        } else if (result.Status == RecycleRestoreResult.NotFound) {
            LogRestoreSendBackPermanentlyDeleted(originalPath, temporaryPath);
        } else {
            LogRestoreSendBackFailed(originalPath, temporaryPath);
        }

        return result;
    }

    // 送回成功時保留呼叫端的原因並帶回新權杖；使用者確認永久刪除（沒有權杖）時項目已不存在，回傳 NotFound；
    // 取消或失敗時項目仍在暫存名稱，回傳 Failed。
    internal static RecycleRestoreOutcome ClassifySendBack(
        RecycleRestoreResult status,
        ShellFileOperationInterop.ShellDeleteOutcome outcome
    ) {
        if (outcome.Aborted || outcome.DeleteResult < 0) {
            return new RecycleRestoreOutcome { Status = RecycleRestoreResult.Failed };
        }

        return outcome.Token is null
            ? new RecycleRestoreOutcome { Status = RecycleRestoreResult.NotFound }
            : new RecycleRestoreOutcome { Status = status, Token = outcome.Token };
    }

    // 還原時 CLR 由 HRESULT 轉出的例外：只有項目或路徑不存在（含 HRESULT 為找不到檔案或路徑的 COMException）視為找不到項目，
    // 其餘 COMException（例如權限或 Shell 錯誤）與其他例外為失敗。
    internal static RecycleRestoreResult ClassifyRestoreException(Exception exception) {
        return exception is FileNotFoundException or DirectoryNotFoundException
            || exception is COMException { HResult: HResultFileNotFound or HResultPathNotFound }
            ? RecycleRestoreResult.NotFound
            : RecycleRestoreResult.Failed;
    }

    // CLR 的 COM 互通會把 HRESULT 轉成 FileNotFoundException、DirectoryNotFoundException、
    // UnauthorizedAccessException 與 IOException，不一定是 COMException。
    internal static bool IsShellFailure(Exception exception) {
        return exception is COMException or InvalidOperationException or IOException or UnauthorizedAccessException;
    }

    /// <summary>
    /// 檢查位元組是否為結構完整的 <c>ITEMIDLIST</c>：逐段讀取 2 位元組長度（含自身），不超出緩衝區，且以長度 0 結尾並剛好用完緩衝區。
    /// </summary>
    internal static bool IsValidItemIdList(byte[] bytes) {
        int position = 0;
        while (position + sizeof(ushort) <= bytes.Length) {
            int size = BitConverter.ToUInt16(bytes, position);
            if (size == 0) {
                return position + sizeof(ushort) == bytes.Length;
            }

            // 每段至少含自身的長度欄位；超出緩衝區的段落也無效。
            if (size < sizeof(ushort) || position + size > bytes.Length) {
                return false;
            }

            position += size;
        }

        return false;
    }

    private static bool PathExists(string path) {
        return File.Exists(path) || Directory.Exists(path);
    }

    // 擁有者視窗用來顯示 Windows 的永久刪除確認；取不到時不設定，對話框沒有擁有者。
    private static async Task<nint> GetOwnerHandleAsync() {
        Application? application = Application.Current;
        if (application is null) {
            return 0;
        }

        try {
            return await application.Dispatcher.InvokeAsync(() => {
                Window? window = application.MainWindow;
                return window is null ? 0 : new WindowInteropHelper(window).Handle;
            });
        } catch (Exception exception) when (exception is InvalidOperationException or System.Threading.Tasks.TaskCanceledException) {
            return 0;
        }
    }

    [LoggerMessage(EventId = 4881, Level = LogLevel.Warning, Message = "資源回收筒刪除失敗：{Path}，HRESULT=0x{HResult:X8}。")]
    private partial void LogRecycleFailed(string path, int hResult);

    [LoggerMessage(EventId = 4882, Level = LogLevel.Error, Message = "資源回收筒刪除發生例外：{Path}。")]
    private partial void LogRecycleException(Exception exception, string path);

    [LoggerMessage(EventId = 4883, Level = LogLevel.Warning, Message = "從資源回收筒還原發生例外：{Path}。")]
    private partial void LogRestoreException(Exception exception, string path);

    [LoggerMessage(EventId = 4884, Level = LogLevel.Warning, Message = "從資源回收筒還原失敗：{Path}，HRESULT=0x{HResult:X8}。")]
    private partial void LogRestoreMoveFailed(string path, int hResult);

    [LoggerMessage(EventId = 4885, Level = LogLevel.Warning, Message = "還原 {Path} 時原路徑已被占用，嘗試把 {TemporaryPath} 送回資源回收筒。")]
    private partial void LogRestoreOccupied(Exception exception, string path, string temporaryPath);

    [LoggerMessage(EventId = 4886, Level = LogLevel.Error, Message = "還原 {Path} 時無法改回原名稱，嘗試把 {TemporaryPath} 送回資源回收筒。")]
    private partial void LogRestoreRenameFailed(Exception exception, string path, string temporaryPath);

    [LoggerMessage(EventId = 4887, Level = LogLevel.Information, Message = "還原 {Path} 失敗後，已把 {TemporaryPath} 送回資源回收筒。")]
    private partial void LogRestoreSentBack(string path, string temporaryPath);

    [LoggerMessage(EventId = 4888, Level = LogLevel.Error, Message = "還原 {Path} 失敗後，無法把 {TemporaryPath} 送回資源回收筒，項目保留在該暫存路徑。")]
    private partial void LogRestoreSendBackFailed(string path, string temporaryPath);

    [LoggerMessage(EventId = 4889, Level = LogLevel.Error, Message = "還原 {Path} 失敗後，把 {TemporaryPath} 送回資源回收筒時發生例外，項目保留在該暫存路徑。")]
    private partial void LogRestoreSendBackException(Exception exception, string path, string temporaryPath);

    [LoggerMessage(EventId = 4890, Level = LogLevel.Warning, Message = "還原 {Path} 失敗後，使用者確認永久刪除 {TemporaryPath}，項目已無法還原。")]
    private partial void LogRestoreSendBackPermanentlyDeleted(string path, string temporaryPath);
}
