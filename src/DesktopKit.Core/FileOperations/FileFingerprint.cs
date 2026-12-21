using System.Text.Json.Serialization;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 操作結果的指紋，用來在還原前判斷結果是否被修改過。檔案比對長度與最後寫入時間，資料夾只比對存在。
/// </summary>
internal sealed record FileFingerprint {
    [JsonPropertyName("IsDirectory")]
    public bool IsDirectory { get; init; }

    [JsonPropertyName("Length")]
    public long Length { get; init; }

    [JsonPropertyName("LastWriteTimeUtcTicks")]
    public long LastWriteTimeUtcTicks { get; init; }

    /// <summary>
    /// 擷取路徑目前的指紋；路徑不存在時回傳 <see langword="null" />。
    /// </summary>
    public static FileFingerprint? Capture(string path) {
        if (Directory.Exists(path)) {
            return new FileFingerprint { IsDirectory = true };
        }

        FileInfo file = new(path);
        if (!file.Exists) {
            return null;
        }

        return new FileFingerprint {
            IsDirectory = false,
            Length = file.Length,
            LastWriteTimeUtcTicks = file.LastWriteTimeUtc.Ticks
        };
    }
}
