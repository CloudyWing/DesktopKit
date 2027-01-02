using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 執行可復原的檔案操作，並把操作紀錄以 <see cref="AtomicFileStore" /> 保存在使用者資料目錄。
/// </summary>
/// <remarks>
/// 正向操作一律不覆寫既有路徑。還原前比對操作結果的指紋，結果被修改、不存在或原路徑被占用時略過該項，不覆寫任何檔案。
/// 檔案的指紋為長度與最後寫入時間，資料夾只記錄存在與否，不偵測資料夾內部的變更。
/// 服務假設同一個紀錄檔只被一個程序使用。
/// </remarks>
public sealed partial class FileOperationService : IFileOperationService, IFileOperationHistoryReader {
    private readonly AtomicFileStore store;
    private readonly FileOperationHistoryOptions options;
    private readonly IRecycleBin? recycleBin;
    private readonly TimeProvider timeProvider;
    private readonly ILogger logger;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Lock loadGate = new();
    private List<JournalGroup> groups = [];
    private volatile bool isLoaded;
    private bool hasUnsavedToken;
    private volatile IReadOnlyList<FileOperationGroup> snapshot = [];

    /// <summary>
    /// 初始化 <see cref="FileOperationService" /> 類別的新執行個體。
    /// </summary>
    /// <param name="store">保存紀錄檔的原子檔案儲存。</param>
    /// <param name="options">紀錄的保存設定。</param>
    /// <param name="recycleBin">資源回收筒；未提供時刪除項目會失敗為 <see cref="FileOperationFailureReason.RecycleBinUnavailable" />。</param>
    /// <param name="timeProvider">時間提供者；未提供時使用 <see cref="TimeProvider.System" />。</param>
    /// <param name="logger">記錄器；未提供時不記錄。</param>
    /// <exception cref="ArgumentNullException"><paramref name="store" /> 或 <paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="FileOperationHistoryOptions.MaxGroups" /> 小於 1，或 <see cref="FileOperationHistoryOptions.MaxAge" /> 不大於零。</exception>
    /// <exception cref="ArgumentException"><see cref="FileOperationHistoryOptions.JournalFileName" /> 為空白。</exception>
    public FileOperationService(
        AtomicFileStore store,
        FileOperationHistoryOptions options,
        IRecycleBin? recycleBin = null,
        TimeProvider? timeProvider = null,
        ILogger<FileOperationService>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxGroups, 1, nameof(options));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.MaxAge, TimeSpan.Zero, nameof(options));
        ArgumentException.ThrowIfNullOrWhiteSpace(options.JournalFileName, nameof(options));

        this.store = store;
        this.options = options;
        this.recycleBin = recycleBin;
        this.timeProvider = timeProvider ?? TimeProvider.System;
        this.logger = logger ?? NullLogger<FileOperationService>.Instance;
    }

    /// <inheritdoc />
    public event EventHandler? HistoryChanged;

    /// <inheritdoc />
    public IReadOnlyList<FileOperationGroup> GetHistory() {
        EnsureLoaded();
        return snapshot;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FileOperationGroup>> GetHistoryAsync(CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        if (isLoaded) {
            return snapshot;
        }

        Task load = Task.Run(EnsureLoaded, CancellationToken.None);

        // 呼叫端取消只結束自己的等待，載入照常完成；之後才失敗的例外在這裡讀取，避免成為未觀察的例外。
        _ = load.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );
        await load.WaitAsync(cancellationToken).ConfigureAwait(false);
        return snapshot;
    }

    /// <inheritdoc />
    public async Task<FileOperationGroup> ExecuteAsync(FileOperationRequest request, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(request);

        // 本方法在檔案操作完成前就把控制權交回呼叫端，呼叫端之後修改清單不得影響本次執行的內容。
        FileOperation[]? operations = request.Operations?.ToArray();
        IProgress<FileOperationProgress>? progress = request.Progress;
        ArgumentException.ThrowIfNullOrWhiteSpace(request.DisplayName, nameof(request));
        if (operations is null || operations.Length == 0) {
            throw new ArgumentException("至少需要一項操作。", nameof(request));
        }

        FileOperationGroup result;
        bool canceled = false;
        bool recorded = false;

        // 執行權空閒時等待會同步完成，ConfigureAwait(false) 不會切換執行緒；ForceYielding 讓檔案操作離開呼叫端的 UI 執行緒。
        await gate.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        try {
            EnsureLoaded();
            JournalGroup group = new() {
                Id = Guid.NewGuid(),
                DisplayName = request.DisplayName,
                CreatedAt = timeProvider.GetUtcNow(),
                Entries = operations.Select(operation => new JournalEntry {
                    Id = Guid.NewGuid(),
                    Kind = operation.Kind,
                    SourcePath = operation.SourcePath,
                    DestinationPath = operation.DestinationPath,
                    Status = FileOperationEntryStatus.NotStarted
                }).ToList()
            };

            int succeeded = 0;
            int failed = 0;
            bool hasReportFailed = false;
            ReportProgress(progress, group, succeeded, failed, ref hasReportFailed);

            try {
                foreach (JournalEntry entry in group.Entries) {
                    if (cancellationToken.IsCancellationRequested) {
                        canceled = true;
                        break;
                    }

                    try {
                        await ExecuteEntryAsync(entry, cancellationToken).ConfigureAwait(false);
                    } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                        canceled = true;
                        break;
                    }

                    if (entry.Status == FileOperationEntryStatus.Failed) {
                        failed++;
                    } else {
                        succeeded++;
                    }

                    ReportProgress(progress, group, succeeded, failed, ref hasReportFailed);
                }
            } catch {
                // 未預期的例外離開前，已執行的項目仍要記入紀錄，否則檔案已變更卻無法還原。
                recorded = await RecordInterruptedGroupAsync(group).ConfigureAwait(false);
                throw;
            }

            groups.Add(group);
            recorded = true;
            PruneAndPublish();
            result = group.ToPublic();
            await PersistAsync(result.DisplayName, result.SucceededCount, result.FailedCount).ConfigureAwait(false);
        } finally {
            gate.Release();
            if (recorded) {
                RaiseHistoryChanged();
            }
        }

        if (canceled) {
            cancellationToken.ThrowIfCancellationRequested();
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<FileUndoResult> UndoGroupAsync(Guid groupId, CancellationToken cancellationToken = default) {
        FileUndoResult result;
        bool changed = false;
        bool canceled = false;
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            EnsureLoaded();
            JournalGroup? group = groups.FirstOrDefault(item => item.Id == groupId);
            if (group is null) {
                return NotFoundResult();
            }

            int restored = 0;
            List<FileUndoSkip> skipped = [];

            try {
                // 依建立順序的反序還原，讓相依的項目（例如先建資料夾再搬入檔案）能依序復原。
                for (int index = group.Entries.Count - 1; index >= 0; index--) {
                    JournalEntry entry = group.Entries[index];
                    if (entry.Status == FileOperationEntryStatus.Failed) {
                        continue;
                    }

                    if (cancellationToken.IsCancellationRequested) {
                        canceled = true;
                        break;
                    }

                    try {
                        FileUndoSkipReason? reason = await UndoEntryCoreAsync(entry, cancellationToken).ConfigureAwait(false);
                        if (reason is null) {
                            restored++;
                            changed = true;
                        } else {
                            skipped.Add(new FileUndoSkip {
                                EntryId = entry.Id,
                                Path = entry.SourcePath,
                                Reason = reason.Value
                            });
                        }
                    } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                        canceled = true;
                        break;
                    }
                }
            } catch {
                // 未預期的例外離開前，已完成的還原與換發的權杖仍要發佈與保存；事件在 finally 於保存之後觸發。
                if (changed) {
                    PublishSnapshot();
                }

                if (changed || hasUnsavedToken) {
                    await PersistBestEffortAsync(group.DisplayName, restored, skipped.Count).ConfigureAwait(false);
                }

                throw;
            }

            // 取消時已完成的還原與換發的權杖仍要發佈與保存，否則記憶體、快照與紀錄檔會彼此不一致。
            result = new FileUndoResult { RestoredCount = restored, Skipped = skipped };
            if (changed) {
                PublishSnapshot();
            }

            if (changed || hasUnsavedToken) {
                await PersistAsync(group.DisplayName, restored, skipped.Count).ConfigureAwait(false);
            }
        } finally {
            gate.Release();
            if (changed) {
                RaiseHistoryChanged();
            }
        }

        if (canceled) {
            cancellationToken.ThrowIfCancellationRequested();
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<FileUndoResult> UndoEntryAsync(Guid groupId, Guid entryId, CancellationToken cancellationToken = default) {
        FileUndoResult result;
        bool changed = false;
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            EnsureLoaded();
            JournalGroup? group = groups.FirstOrDefault(item => item.Id == groupId);
            JournalEntry? entry = group?.Entries.FirstOrDefault(item => item.Id == entryId);
            if (group is null || entry is null) {
                return NotFoundResult();
            }

            FileUndoSkipReason? reason = await UndoEntryCoreAsync(entry, cancellationToken).ConfigureAwait(false);
            changed = reason is null;
            result = reason is null
                ? new FileUndoResult { RestoredCount = 1, Skipped = [] }
                : new FileUndoResult {
                    RestoredCount = 0,
                    Skipped = [new FileUndoSkip { EntryId = entry.Id, Path = entry.SourcePath, Reason = reason.Value }]
                };
            if (changed) {
                PublishSnapshot();
            }

            if (changed || hasUnsavedToken) {
                await PersistAsync(group.DisplayName, changed ? 1 : 0, changed ? 0 : 1).ConfigureAwait(false);
            }
        } finally {
            gate.Release();
            if (changed) {
                RaiseHistoryChanged();
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async Task ClearHistoryAsync(CancellationToken cancellationToken = default) {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            EnsureLoaded();
            groups = [];
            PublishSnapshot();
            await PersistAsync("清除紀錄", 0, 0).ConfigureAwait(false);
        } finally {
            gate.Release();
            RaiseHistoryChanged();
        }
    }

    private static FileUndoResult NotFoundResult() {
        return new FileUndoResult {
            RestoredCount = 0,
            Skipped = [new FileUndoSkip { EntryId = Guid.Empty, Path = "", Reason = FileUndoSkipReason.NotFound }]
        };
    }

    private static bool PathExists(string path) {
        return File.Exists(path) || Directory.Exists(path);
    }

    private static bool IsSameVolume(string first, string second) {
        return string.Equals(Path.GetPathRoot(first), Path.GetPathRoot(second), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsInside(string parent, string candidate) {
        string prefix = parent.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ParentExists(string path) {
        string? parent = Path.GetDirectoryName(path);
        return parent is not null && Directory.Exists(parent);
    }

    // created 依建立順序記錄本次操作建立的資料夾與檔案，失敗時只清理這些項目。
    private static void CopyDirectory(string source, string destination, List<string> created) {
        if (Directory.Exists(destination)) {
            throw new IOException($"目的資料夾已存在：{destination}");
        }

        Directory.CreateDirectory(destination);
        created.Add(destination);
        foreach (string file in Directory.EnumerateFiles(source)) {
            string target = Path.Combine(destination, Path.GetFileName(file));

            // 複製成功才登記：複製失敗時目的檔可能是其他程序剛建立的同名檔案，清理不可刪除它。
            File.Copy(file, target, false);
            created.Add(target);
        }

        foreach (string directory in Directory.EnumerateDirectories(source)) {
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)), created);
        }
    }

    // 依建立的反序移除；資料夾只在空的時候移除，不刪除其他程序放進來的內容。
    private static void RemoveCreated(List<string> created) {
        for (int index = created.Count - 1; index >= 0; index--) {
            string path = created[index];
            try {
                if (File.Exists(path)) {
                    // File.Copy 會帶入來源的唯讀屬性，唯讀的複本要先移除屬性才能刪除。
                    File.SetAttributes(path, File.GetAttributes(path) & ~FileAttributes.ReadOnly);
                    File.Delete(path);
                } else if (Directory.Exists(path)) {
                    Directory.Delete(path, false);
                }
            } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                // 盡力清理，無法移除的項目保留，不遮蔽原本的失敗原因。
            }
        }
    }

    private static void Fail(JournalEntry entry, FileOperationFailureReason reason) {
        entry.Status = FileOperationEntryStatus.Failed;
        entry.FailureReason = reason;
    }

    private static void Complete(JournalEntry entry, string resultPath) {
        entry.Status = FileOperationEntryStatus.Done;
        entry.FailureReason = FileOperationFailureReason.None;
        entry.Fingerprint = FileFingerprint.Capture(resultPath);
    }

    private async Task ExecuteEntryAsync(JournalEntry entry, CancellationToken cancellationToken) {
        try {
            switch (entry.Kind) {
                case FileOperationKind.Move:
                case FileOperationKind.Rename:
                    ExecuteMove(entry);
                    break;
                case FileOperationKind.Copy:
                    ExecuteCopy(entry);
                    break;
                case FileOperationKind.Delete:
                    await ExecuteDeleteAsync(entry, cancellationToken).ConfigureAwait(false);
                    break;
                case FileOperationKind.CreateFolder:
                    ExecuteCreateFolder(entry);
                    break;
                default:
                    Fail(entry, FileOperationFailureReason.IOError);
                    break;
            }
        } catch (UnauthorizedAccessException exception) {
            LogOperationFailed(exception, entry.Kind, entry.SourcePath);
            Fail(entry, FileOperationFailureReason.AccessDenied);
        } catch (IOException exception) {
            LogOperationFailed(exception, entry.Kind, entry.SourcePath);
            Fail(entry, FileOperationFailureReason.IOError);
        }
    }

    private static void ExecuteMove(JournalEntry entry) {
        string source = entry.SourcePath;
        string destination = entry.DestinationPath!;
        bool isFile = File.Exists(source);
        bool isDirectory = !isFile && Directory.Exists(source);
        if (!isFile && !isDirectory) {
            Fail(entry, FileOperationFailureReason.SourceMissing);
            return;
        }

        if (PathExists(destination)) {
            Fail(entry, FileOperationFailureReason.DestinationExists);
            return;
        }

        if (isDirectory && !IsSameVolume(source, destination)) {
            Fail(entry, FileOperationFailureReason.CrossVolumeFolderMove);
            return;
        }

        if (!ParentExists(destination)) {
            Fail(entry, FileOperationFailureReason.IOError);
            return;
        }

        if (isFile) {
            File.Move(source, destination, false);
        } else {
            Directory.Move(source, destination);
        }

        Complete(entry, destination);
    }

    private static void ExecuteCopy(JournalEntry entry) {
        string source = entry.SourcePath;
        string destination = entry.DestinationPath!;
        bool isFile = File.Exists(source);
        bool isDirectory = !isFile && Directory.Exists(source);
        if (!isFile && !isDirectory) {
            Fail(entry, FileOperationFailureReason.SourceMissing);
            return;
        }

        if (PathExists(destination)) {
            Fail(entry, FileOperationFailureReason.DestinationExists);
            return;
        }

        // 複製資料夾到自己的子資料夾會無限遞迴。
        if (!ParentExists(destination) || (isDirectory && IsInside(source, destination))) {
            Fail(entry, FileOperationFailureReason.IOError);
            return;
        }

        if (isFile) {
            File.Copy(source, destination, false);
        } else {
            List<string> created = [];
            try {
                CopyDirectory(source, destination, created);
            } catch {
                // 只移除本次操作建立的項目；其他程序在競態中建立的同名資料夾與其內容不會被刪除。
                RemoveCreated(created);
                throw;
            }
        }

        Complete(entry, destination);
    }

    private async Task ExecuteDeleteAsync(JournalEntry entry, CancellationToken cancellationToken) {
        if (recycleBin is null || !recycleBin.IsSupported) {
            Fail(entry, FileOperationFailureReason.RecycleBinUnavailable);
            return;
        }

        if (!PathExists(entry.SourcePath)) {
            Fail(entry, FileOperationFailureReason.SourceMissing);
            return;
        }

        RecycleResult result = await recycleBin.RecycleAsync(entry.SourcePath, cancellationToken).ConfigureAwait(false);
        switch (result.Status) {
            case RecycleStatus.Recycled:
                entry.Status = FileOperationEntryStatus.Done;
                entry.FailureReason = FileOperationFailureReason.None;
                entry.RecycleToken = result.Token;
                break;
            case RecycleStatus.PermanentlyDeleted:
                entry.Status = FileOperationEntryStatus.NotUndoable;
                entry.FailureReason = FileOperationFailureReason.PermanentlyDeleted;
                break;
            case RecycleStatus.Cancelled:
                Fail(entry, FileOperationFailureReason.UserCancelled);
                break;
            default:
                Fail(entry, FileOperationFailureReason.IOError);
                break;
        }
    }

    private static void ExecuteCreateFolder(JournalEntry entry) {
        if (PathExists(entry.SourcePath)) {
            Fail(entry, FileOperationFailureReason.DestinationExists);
            return;
        }

        Directory.CreateDirectory(entry.SourcePath);
        Complete(entry, entry.SourcePath);
    }

    // 回傳 null 表示已還原；否則為略過原因，項目狀態不變。
    private async Task<FileUndoSkipReason?> UndoEntryCoreAsync(JournalEntry entry, CancellationToken cancellationToken) {
        switch (entry.Status) {
            case FileOperationEntryStatus.Undone:
                return FileUndoSkipReason.AlreadyUndone;
            case FileOperationEntryStatus.Done:
                break;
            default:
                return FileUndoSkipReason.NotUndoable;
        }

        try {
            FileUndoSkipReason? reason = entry.Kind switch {
                FileOperationKind.Move or FileOperationKind.Rename => UndoMove(entry),
                FileOperationKind.Copy => await UndoCopyAsync(entry, cancellationToken).ConfigureAwait(false),
                FileOperationKind.Delete => await UndoDeleteAsync(entry, cancellationToken).ConfigureAwait(false),
                FileOperationKind.CreateFolder => UndoCreateFolder(entry),
                _ => FileUndoSkipReason.Failed
            };

            if (reason is null) {
                entry.Status = FileOperationEntryStatus.Undone;
            }

            return reason;
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            LogUndoFailed(exception, entry.Kind, entry.SourcePath);
            return FileUndoSkipReason.Failed;
        }
    }

    private static FileUndoSkipReason? CheckResult(JournalEntry entry, string resultPath) {
        FileFingerprint? current = FileFingerprint.Capture(resultPath);
        if (current is null) {
            return FileUndoSkipReason.TargetMissing;
        }

        return entry.Fingerprint is not null && entry.Fingerprint != current ? FileUndoSkipReason.TargetChanged : null;
    }

    private static FileUndoSkipReason? UndoMove(JournalEntry entry) {
        string current = entry.DestinationPath!;
        string original = entry.SourcePath;
        FileUndoSkipReason? reason = CheckResult(entry, current);
        if (reason is not null) {
            return reason;
        }

        if (PathExists(original)) {
            return FileUndoSkipReason.OriginalPathOccupied;
        }

        string? parent = Path.GetDirectoryName(original);
        if (parent is not null) {
            Directory.CreateDirectory(parent);
        }

        if (File.Exists(current)) {
            File.Move(current, original, false);
        } else {
            Directory.Move(current, original);
        }

        return null;
    }

    private async Task<FileUndoSkipReason?> UndoCopyAsync(JournalEntry entry, CancellationToken cancellationToken) {
        string copy = entry.DestinationPath!;
        FileUndoSkipReason? reason = CheckResult(entry, copy);
        if (reason is not null) {
            return reason;
        }

        if (recycleBin is null || !recycleBin.IsSupported) {
            return FileUndoSkipReason.Failed;
        }

        RecycleResult result = await recycleBin.RecycleAsync(copy, cancellationToken).ConfigureAwait(false);
        return result.Status is RecycleStatus.Recycled or RecycleStatus.PermanentlyDeleted ? null : FileUndoSkipReason.Failed;
    }

    private async Task<FileUndoSkipReason?> UndoDeleteAsync(JournalEntry entry, CancellationToken cancellationToken) {
        if (recycleBin is null || !recycleBin.IsSupported) {
            return FileUndoSkipReason.Failed;
        }

        if (string.IsNullOrEmpty(entry.RecycleToken)) {
            return FileUndoSkipReason.NotFound;
        }

        RecycleRestoreOutcome outcome = await recycleBin
            .RestoreAsync(entry.RecycleToken, entry.SourcePath, cancellationToken)
            .ConfigureAwait(false);

        // 還原放不回原路徑時，回收筒會把項目重新送回並換發權杖；不更新的話，這個項目之後就無法再還原。
        if (outcome.Status != RecycleRestoreResult.Restored && !string.IsNullOrEmpty(outcome.Token)) {
            entry.RecycleToken = outcome.Token;
            hasUnsavedToken = true;
        }

        return outcome.Status switch {
            RecycleRestoreResult.Restored => null,
            RecycleRestoreResult.OriginalPathOccupied => FileUndoSkipReason.OriginalPathOccupied,
            RecycleRestoreResult.NotFound => FileUndoSkipReason.NotFound,
            _ => FileUndoSkipReason.Failed
        };
    }

    private static FileUndoSkipReason? UndoCreateFolder(JournalEntry entry) {
        string folder = entry.SourcePath;
        FileUndoSkipReason? reason = CheckResult(entry, folder);
        if (reason is not null) {
            return reason;
        }

        if (Directory.EnumerateFileSystemEntries(folder).Any()) {
            return FileUndoSkipReason.FolderNotEmpty;
        }

        Directory.Delete(folder, false);
        return null;
    }

    private void EnsureLoaded() {
        if (isLoaded) {
            return;
        }

        // 載入不使用 gate：批次持有 gate 期間可能需要 UI 執行緒，讀取紀錄若等待 gate 會互相等待。
        // 鎖的順序固定為先 gate 後 loadGate；持有 loadGate 時不可取得 gate。
        lock (loadGate) {
            if (isLoaded) {
                return;
            }

            FileReadResult read = store.Read(options.JournalFileName);
            List<JournalGroup> loaded = [];
            if (read.Exists) {
                int skipped = 0;
                try {
                    loaded = FileOperationJournal.Parse(read.Content, out skipped);
                    if (skipped > 0) {
                        LogGroupsSkipped(skipped, options.JournalFileName);
                    }
                } catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException) {
                    LogJournalCorrupt(exception, options.JournalFileName);
                    KeepCorruptCopy(read.Content);
                    loaded = [];
                }
            }

            groups = loaded;
            PruneAndPublish();
            isLoaded = true;
        }
    }

    // AtomicFileStore 沒有改名 API，改以內容複本寫到 .corrupt- 檔，原檔在下一次寫入時被空紀錄取代。
    private void KeepCorruptCopy(byte[] content) {
        string stamp = timeProvider.GetUtcNow().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        string name = $"{options.JournalFileName}.corrupt-{stamp}";
        try {
            store.WriteAsync(name, content).GetAwaiter().GetResult();
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            LogCorruptCopyFailed(exception, name);
        }
    }

    private void PruneAndPublish() {
        DateTimeOffset cutoff = timeProvider.GetUtcNow() - options.MaxAge;
        groups.RemoveAll(group => group.CreatedAt < cutoff);
        if (groups.Count > options.MaxGroups) {
            groups.RemoveRange(0, groups.Count - options.MaxGroups);
        }

        PublishSnapshot();
    }

    private void PublishSnapshot() {
        snapshot = groups.AsEnumerable().Reverse().Select(group => group.ToPublic()).ToList();
    }

    private async Task PersistAsync(string displayName, int succeeded, int failed) {
        try {
            AtomicWriteResult result = await store
                .WriteAsync(options.JournalFileName, FileOperationJournal.Serialize(groups))
                .ConfigureAwait(false);
            if (result.Status != AtomicWriteStatus.Saved) {
                throw new IOException($"紀錄檔寫入未完成：{result.Status}。");
            }

            hasUnsavedToken = false;
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            // 檔案操作已經執行，不回滾；擲出讓呼叫端知道紀錄沒有保存。
            LogJournalWriteFailed(exception, displayName, succeeded, failed);
            throw exception as IOException ?? new IOException("紀錄檔寫入失敗。", exception);
        }
    }

    // 例外離開前的保存是補救動作，失敗時 PersistAsync 已記錄，不讓它遮蓋原本的例外。
    private async Task PersistBestEffortAsync(string displayName, int succeeded, int failed) {
        try {
            await PersistAsync(displayName, succeeded, failed).ConfigureAwait(false);
        } catch (IOException) {
            // 已由 PersistAsync 記錄。
        }
    }

    // 回傳是否已把群組加入紀錄；沒有任何項目被處理過時不建立群組。
    private async Task<bool> RecordInterruptedGroupAsync(JournalGroup group) {
        if (group.Entries.All(entry => entry.Status == FileOperationEntryStatus.NotStarted)) {
            return false;
        }

        groups.Add(group);
        PruneAndPublish();
        FileOperationGroup result = group.ToPublic();
        await PersistBestEffortAsync(result.DisplayName, result.SucceededCount, result.FailedCount).ConfigureAwait(false);
        return true;
    }

    private void ReportProgress(
        IProgress<FileOperationProgress>? progress,
        JournalGroup group,
        int succeeded,
        int failed,
        ref bool hasReportFailed
    ) {
        if (progress is null) {
            return;
        }

        try {
            progress.Report(new FileOperationProgress {
                TotalCount = group.Entries.Count,
                ProcessedCount = succeeded + failed,
                SucceededCount = succeeded,
                FailedCount = failed
            });
        } catch (Exception exception) {
            // 進度只供畫面顯示，接收端失敗不得中斷檔案操作；含接收端自行擲出的取消例外。
            if (!hasReportFailed) {
                hasReportFailed = true;
                LogProgressReportFailed(exception, group.DisplayName);
            }
        }
    }

    private void RaiseHistoryChanged() {
        HistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    [LoggerMessage(EventId = 4931, Level = LogLevel.Error, Message = "操作紀錄檔 {FileName} 損毀，以空紀錄啟動。")]
    private partial void LogJournalCorrupt(Exception exception, string fileName);

    [LoggerMessage(EventId = 4932, Level = LogLevel.Warning, Message = "操作紀錄檔 {FileName} 有 {Count} 個群組欄位缺漏或無法解析，已略過。")]
    private partial void LogGroupsSkipped(int count, string fileName);

    [LoggerMessage(EventId = 4933, Level = LogLevel.Error, Message = "無法保存損毀紀錄檔的複本 {FileName}。")]
    private partial void LogCorruptCopyFailed(Exception exception, string fileName);

    [LoggerMessage(EventId = 4934, Level = LogLevel.Error, Message = "操作紀錄寫入失敗；檔案操作已執行：{DisplayName}，成功 {Succeeded} 筆，失敗 {Failed} 筆。")]
    private partial void LogJournalWriteFailed(Exception exception, string displayName, int succeeded, int failed);

    [LoggerMessage(EventId = 4935, Level = LogLevel.Warning, Message = "{Kind} 操作失敗：{Path}。")]
    private partial void LogOperationFailed(Exception exception, FileOperationKind kind, string path);

    [LoggerMessage(EventId = 4936, Level = LogLevel.Warning, Message = "還原 {Kind} 失敗：{Path}。")]
    private partial void LogUndoFailed(Exception exception, FileOperationKind kind, string path);

    [LoggerMessage(EventId = 4937, Level = LogLevel.Warning, Message = "操作 {DisplayName} 的進度回報失敗，檔案操作照常進行。")]
    private partial void LogProgressReportFailed(Exception exception, string displayName);
}
