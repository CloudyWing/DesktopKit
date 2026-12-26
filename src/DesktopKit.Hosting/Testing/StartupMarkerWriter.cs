using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 在第一次畫面完成時寫入啟動完成標記檔，供外部測試程序等待。每個處理序只寫入一次。
/// </summary>
internal sealed partial class StartupMarkerWriter {
    internal const string Schema = "desktopkit.startup-marker.v1";

    private readonly string markerPath;
    private readonly ILogger<StartupMarkerWriter> logger;
    private readonly TimeProvider timeProvider;
    private int written;

    internal StartupMarkerWriter(
        string markerPath,
        ILogger<StartupMarkerWriter>? logger = null,
        TimeProvider? timeProvider = null
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(markerPath);

        this.markerPath = markerPath;
        this.logger = logger ?? NullLogger<StartupMarkerWriter>.Instance;
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// 寫入標記檔，每個處理序只寫一次。
    /// </summary>
    /// <param name="rootComponentType">實際渲染的 App 根元件型別，寫入標記的 <c>rootComponent</c> 欄位。</param>
    internal void TryWrite(Type rootComponentType) {
        ArgumentNullException.ThrowIfNull(rootComponentType);

        // WebView 重建使根元件重新建立時，firstRender 會再次為 true，因此以旗標保證每個處理序只寫一次。
        if (Interlocked.Exchange(ref written, 1) != 0) {
            return;
        }

        try {
            AtomicSignalFile.Write(markerPath, BuildContent(rootComponentType));
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            LogWriteFailed(exception);
        }
    }

    private byte[] BuildContent(Type rootComponentType) {
        MarkerPayload payload = new() {
            Schema = Schema,
            ProcessId = Environment.ProcessId,
            RootComponent = rootComponentType.FullName,
            WrittenAtUtc = timeProvider.GetUtcNow().UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
        };
        return new UTF8Encoding(false).GetBytes(JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    [LoggerMessage(EventId = 4956, Level = LogLevel.Warning, Message = "無法寫入啟動完成標記檔，已放棄。")]
    private partial void LogWriteFailed(Exception exception);

    // 標記檔由外部測試程序讀取，鍵名固定為 camelCase，不隨成員名稱或混淆改變。
    private sealed class MarkerPayload {
        [JsonPropertyName("schema")]
        public required string Schema { get; init; }

        [JsonPropertyName("processId")]
        public int ProcessId { get; init; }

        [JsonPropertyName("rootComponent")]
        public string? RootComponent { get; init; }

        [JsonPropertyName("writtenAtUtc")]
        public required string WrittenAtUtc { get; init; }
    }
}
