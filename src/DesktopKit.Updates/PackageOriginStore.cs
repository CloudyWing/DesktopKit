using System.Text;
using System.Text.Json;
using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 記錄套件目錄內每個套件是從哪個更新來源下載的。
/// </summary>
/// <remarks>
/// 紀錄檔存在但無法讀取或內容損毀時，目錄內現有的套件一律視為來源不明，與指定的任何來源都不相符；紀錄檔不存在則沒有任何紀錄。
/// </remarks>
internal sealed class PackageOriginStore {
    /// <summary>
    /// 紀錄檔名。Velopack 下載後會清除套件目錄內的 *.nupkg 與 *.partial，不可使用這兩種副檔名。
    /// </summary>
    private const string RecordFileName = ".desktopkit-origins.json";

    private readonly string directory;
    private readonly AtomicFileStore store;

    public PackageOriginStore(string directory) {
        this.directory = directory;
        store = new AtomicFileStore(directory);
    }

    /// <summary>
    /// 取得套件是否有紀錄且來自指定來源。
    /// </summary>
    /// <param name="packageFileName">套件檔名。</param>
    /// <param name="sourceKey">來源鍵。</param>
    /// <returns>若紀錄的來源等於指定來源則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    public bool IsFrom(string packageFileName, string sourceKey) {
        return Load().TryGetValue(packageFileName, out string? recorded)
            && string.Equals(recorded, HashSource(sourceKey), StringComparison.Ordinal);
    }

    /// <summary>
    /// 取得套件是否有紀錄且來自指定來源以外的來源。
    /// </summary>
    /// <param name="packageFileName">套件檔名。</param>
    /// <param name="sourceKey">來源鍵。</param>
    /// <returns>若有紀錄且來源不同則為 <see langword="true" />；沒有紀錄或來源相同則為 <see langword="false" />。</returns>
    public bool IsFromOtherSource(string packageFileName, string sourceKey) {
        return Load().TryGetValue(packageFileName, out string? recorded)
            && !string.Equals(recorded, HashSource(sourceKey), StringComparison.Ordinal);
    }

    /// <summary>
    /// 記錄套件的下載來源。
    /// </summary>
    /// <param name="packageFileName">套件檔名。</param>
    /// <param name="sourceKey">來源鍵。</param>
    /// <returns>代表寫入作業的工作。</returns>
    public Task RecordAsync(string packageFileName, string sourceKey) {
        Dictionary<string, string> records = Load();
        records[packageFileName] = HashSource(sourceKey);
        return SaveAsync(records);
    }

    /// <summary>
    /// 移除套件的下載來源紀錄。
    /// </summary>
    /// <param name="packageFileName">套件檔名。</param>
    /// <returns>代表寫入作業的工作。</returns>
    public Task RemoveAsync(string packageFileName) {
        if (!File.Exists(Path.Combine(directory, RecordFileName))) {
            return Task.CompletedTask;
        }

        // 讀不到內容時仍要改寫，避免舊紀錄在之後恢復可讀時套用到新檔案上。
        Dictionary<string, string> records = Load();
        records.Remove(packageFileName);
        return SaveAsync(records);
    }

    private static string HashSource(string sourceKey) {
        // 自訂來源的網址可能在查詢字串帶有權杖，只保存雜湊，不把網址寫入磁碟。
        return AtomicFileStore.ComputeSha256(Encoding.UTF8.GetBytes(sourceKey));
    }

    private Dictionary<string, string> Load() {
        // NTFS 的檔名不分大小寫，比對方式需一致，否則大小寫不同的同一個檔案會沿用舊紀錄。
        Dictionary<string, string> records = new(StringComparer.OrdinalIgnoreCase);
        try {
            FileReadResult file = store.Read(RecordFileName);
            if (!file.Exists) {
                return records;
            }

            if (JsonSerializer.Deserialize<Dictionary<string, string?>>(file.Content) is not { } saved) {
                MarkPackagesUnknown(records);
                return records;
            }

            foreach ((string name, string? sourceHash) in saved) {
                records[name] = sourceHash ?? string.Empty;
            }

            return records;
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException) {
            records.Clear();
            MarkPackagesUnknown(records);
            return records;
        }
    }

    private void MarkPackagesUnknown(Dictionary<string, string> records) {
        // 空字串與任何來源的雜湊都不相符。之後改寫紀錄檔時一併寫入，來源不明的狀態不會因改寫而消失。
        foreach (string path in Directory.EnumerateFiles(directory, "*.nupkg")) {
            records[Path.GetFileName(path)] = string.Empty;
        }
    }

    private async Task SaveAsync(Dictionary<string, string> records) {
        Dictionary<string, string> existing = records
            .Where(record => File.Exists(Path.Combine(directory, record.Key)))
            .ToDictionary(record => record.Key, record => record.Value, StringComparer.OrdinalIgnoreCase);

        await store.WriteAsync(RecordFileName, JsonSerializer.SerializeToUtf8Bytes(existing)).ConfigureAwait(false);
    }
}
