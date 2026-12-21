using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Tests.FileOperations;

/// <summary>
/// 以資料夾模擬資源回收筒：回收時把項目搬到暫存資料夾，還原時搬回原路徑且不覆寫。
/// </summary>
internal sealed class FakeRecycleBin : IRecycleBin {
    private readonly string binDirectory;
    private readonly Dictionary<string, string> items = [];

    public FakeRecycleBin(string binDirectory) {
        this.binDirectory = binDirectory;
        Directory.CreateDirectory(binDirectory);
    }

    public bool IsSupported { get; set; } = true;

    /// <summary>
    /// 下一次回收強制回傳的狀態；為 <see langword="null" /> 時實際回收。
    /// </summary>
    public RecycleStatus? ForcedStatus { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出原路徑被占用時是否換發新權杖，模擬把項目重新送回資源回收筒。
    /// </summary>
    public bool ReissueTokenWhenOccupied { get; set; }

    public int RecycleCount { get; private set; }

    /// <summary>
    /// 每次還原完成後呼叫，供測試在還原進行到一半時取消。
    /// </summary>
    public Action? AfterRestore { get; set; }

    /// <summary>
    /// 每次回收完成後呼叫，供測試在操作進行到一半時取消。
    /// </summary>
    public Action? AfterRecycle { get; set; }

    public Task<RecycleResult> RecycleAsync(string path, CancellationToken cancellationToken = default) {
        RecycleCount++;
        if (ForcedStatus is RecycleStatus forced && forced != RecycleStatus.Recycled) {
            if (forced == RecycleStatus.PermanentlyDeleted) {
                DeleteNow(path);
            }

            return Task.FromResult(new RecycleResult { Status = forced });
        }

        string token = Guid.NewGuid().ToString("N");
        string stored = Path.Combine(binDirectory, token);
        if (File.Exists(path)) {
            File.Move(path, stored);
        } else {
            Directory.Move(path, stored);
        }

        items[token] = stored;
        AfterRecycle?.Invoke();
        return Task.FromResult(new RecycleResult { Status = RecycleStatus.Recycled, Token = token });
    }

    public Task<RecycleRestoreOutcome> RestoreAsync(string token, string originalPath, CancellationToken cancellationToken = default) {
        if (!items.TryGetValue(token, out string? stored) || !(File.Exists(stored) || Directory.Exists(stored))) {
            return Task.FromResult(new RecycleRestoreOutcome { Status = RecycleRestoreResult.NotFound });
        }

        if (File.Exists(originalPath) || Directory.Exists(originalPath)) {
            if (ReissueTokenWhenOccupied) {
                // 模擬真實資源回收筒：項目重新送回後換發新權杖，舊權杖失效。
                string newToken = Guid.NewGuid().ToString("N");
                items.Remove(token);
                items[newToken] = stored;
                AfterRestore?.Invoke();
                return Task.FromResult(new RecycleRestoreOutcome { Status = RecycleRestoreResult.OriginalPathOccupied, Token = newToken });
            }

            return Task.FromResult(new RecycleRestoreOutcome { Status = RecycleRestoreResult.OriginalPathOccupied });
        }

        if (File.Exists(stored)) {
            File.Move(stored, originalPath, false);
        } else {
            Directory.Move(stored, originalPath);
        }

        items.Remove(token);
        AfterRestore?.Invoke();
        return Task.FromResult(new RecycleRestoreOutcome { Status = RecycleRestoreResult.Restored });
    }

    /// <summary>
    /// 模擬使用者清空資源回收筒。
    /// </summary>
    public void Empty() {
        foreach (string stored in items.Values) {
            DeleteNow(stored);
        }

        items.Clear();
    }

    private static void DeleteNow(string path) {
        if (File.Exists(path)) {
            File.Delete(path);
        } else if (Directory.Exists(path)) {
            Directory.Delete(path, true);
        }
    }
}
