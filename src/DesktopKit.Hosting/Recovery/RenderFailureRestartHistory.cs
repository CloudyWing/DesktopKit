using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 跨程序保存換手時間，使重啟次數上限在新程序仍然有效。
/// </summary>
/// <remarks>
/// 保存在使用者資料目錄的 <see cref="FileName" />，格式為只有 <c>restartsUtc</c> 時間陣列的 JSON。
/// 讀取與寫入失敗都只記錄，不擲出例外，不因紀錄檔問題阻止換手。
/// 單一執行個體下同一時間只有一個程序寫入；停用單一執行個體且多個執行個體同時失效時，以最後寫入者為準，可能少計次數。
/// </remarks>
internal sealed class RenderFailureRestartHistory {
    internal const string FileName = "render-failure-restarts.json";

    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly AtomicFileStore store;
    private readonly ILogger logger;

    internal RenderFailureRestartHistory(AtomicFileStore store, ILogger logger) {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(logger);

        this.store = store;
        this.logger = logger;
    }

    /// <summary>
    /// 讀取時間範圍內的換手時間。
    /// </summary>
    /// <remarks>
    /// 保留晚於 <c>now - window</c> 且不晚於 <paramref name="now" /> 的項目；晚於目前時間的項目丟棄（系統時鐘被調回時少計，不多計），無法解析的項目略過。
    /// 檔案不存在回傳空集合；讀取或解析失敗時記錄 4906 後回傳空集合。
    /// </remarks>
    /// <param name="now">目前時間。</param>
    /// <param name="window">計算次數的時間範圍。</param>
    /// <returns>範圍內的換手時間。</returns>
    internal IReadOnlyList<DateTimeOffset> LoadRecent(DateTimeOffset now, TimeSpan window) {
        try {
            FileReadResult read = store.Read(FileName);
            if (!read.Exists) {
                return [];
            }

            HistoryFile? file = JsonSerializer.Deserialize<HistoryFile>(read.Content);
            List<DateTimeOffset> recent = [];
            foreach (string? text in file?.RestartsUtc ?? []) {
                if (DateTimeOffset.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset timestamp)
                    && timestamp <= now
                    && now - timestamp < window
                ) {
                    recent.Add(timestamp);
                }
            }

            return recent;
        } catch (Exception exception) {
            RenderFailureLog.ReadRestartHistoryFailed(logger, exception);
            return [];
        }
    }

    /// <summary>
    /// 寫入範圍內的換手時間與這一次的時間，在呼叫端執行緒同步等待寫入完成。
    /// </summary>
    /// <param name="recent">範圍內既有的換手時間。</param>
    /// <param name="now">這一次的換手時間。</param>
    /// <returns>寫入成功時為 <see langword="true" />；失敗時記錄 4907 並為 <see langword="false" />，不擲出例外。</returns>
    internal bool Save(IReadOnlyList<DateTimeOffset> recent, DateTimeOffset now) {
        ArgumentNullException.ThrowIfNull(recent);

        try {
            HistoryFile file = new() {
                RestartsUtc = [.. recent.Append(now).Select(item => item.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture))]
            };
            byte[] content = JsonSerializer.SerializeToUtf8Bytes(file, SerializerOptions);
            store.WriteAsync(FileName, content).GetAwaiter().GetResult();
            return true;
        } catch (Exception exception) {
            RenderFailureLog.WriteRestartHistoryFailed(logger, exception);
            return false;
        }
    }

    private sealed class HistoryFile {
        [JsonPropertyName("restartsUtc")]
        public List<string?>? RestartsUtc { get; set; }
    }
}
