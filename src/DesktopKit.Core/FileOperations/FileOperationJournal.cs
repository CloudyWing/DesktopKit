using System.Text.Json;
using System.Text.Json.Serialization;

namespace CloudyWing.DesktopKit.Core;

internal sealed class JournalEntry {
    public Guid Id { get; set; }

    public FileOperationKind Kind { get; set; }

    public required string SourcePath { get; set; }

    public string? DestinationPath { get; set; }

    public FileOperationEntryStatus Status { get; set; }

    public FileOperationFailureReason FailureReason { get; set; }

    // 資源回收筒的還原權杖，只存在紀錄檔，不出現在公開型別。
    public string? RecycleToken { get; set; }

    public FileFingerprint? Fingerprint { get; set; }

    public FileOperationEntry ToPublic() {
        return new FileOperationEntry {
            Id = Id,
            Kind = Kind,
            SourcePath = SourcePath,
            DestinationPath = DestinationPath,
            Status = Status,
            FailureReason = FailureReason
        };
    }
}

internal sealed class JournalGroup {
    public Guid Id { get; set; }

    public required string DisplayName { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public required List<JournalEntry> Entries { get; set; }

    public FileOperationGroup ToPublic() {
        return new FileOperationGroup {
            Id = Id,
            DisplayName = DisplayName,
            CreatedAt = CreatedAt,
            Entries = Entries.Select(entry => entry.ToPublic()).ToList()
        };
    }
}

/// <summary>
/// 操作紀錄檔的序列化與解析。結構為 <c>{ "Version": 1, "Groups": [ ... ] }</c>。
/// </summary>
internal static class FileOperationJournal {
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions SerializerOptions = new() {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static byte[] Serialize(IReadOnlyList<JournalGroup> groups) {
        JournalFile file = new() { Version = CurrentVersion, Groups = groups.ToList() };
        return JsonSerializer.SerializeToUtf8Bytes(file, SerializerOptions);
    }

    /// <summary>
    /// 解析紀錄檔；欄位缺漏或無法解析的單一群組略過並計入 <paramref name="skippedGroups" />。
    /// </summary>
    /// <exception cref="JsonException">整個檔案無法解析、不是物件、版本不支援或沒有群組陣列。</exception>
    public static List<JournalGroup> Parse(byte[] content, out int skippedGroups) {
        skippedGroups = 0;
        using JsonDocument document = JsonDocument.Parse(content);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("Version", out JsonElement version)
            || version.ValueKind != JsonValueKind.Number
            || version.GetInt32() != CurrentVersion
            || !root.TryGetProperty("Groups", out JsonElement groups)
            || groups.ValueKind != JsonValueKind.Array) {
            throw new JsonException("紀錄檔的結構不是預期的版本。");
        }

        List<JournalGroup> result = [];
        foreach (JsonElement element in groups.EnumerateArray()) {
            JournalGroup? group = TryParseGroup(element);
            if (group is null) {
                skippedGroups++;
            } else {
                result.Add(group);
            }
        }

        return result;
    }

    private static JournalGroup? TryParseGroup(JsonElement element) {
        try {
            JournalGroup? group = element.Deserialize<JournalGroup>(SerializerOptions);
            if (group is null
                || group.Id == Guid.Empty
                || group.DisplayName is null
                || group.Entries is null
                || group.Entries.Any(entry => !IsValidEntry(entry))) {
                return null;
            }

            return group;
        } catch (Exception exception) when (exception is JsonException or InvalidOperationException) {
            return null;
        }
    }

    // 搬移、重新命名與複製的還原與指紋都用到目的路徑，缺少時整個群組視為損毀。
    // 路徑為空字串或純空白的項目無法還原（還原時會擲出未攔截的 ArgumentException），同樣視為損毀。
    private static bool IsValidEntry(JournalEntry? entry) {
        if (entry is null || entry.Id == Guid.Empty || string.IsNullOrWhiteSpace(entry.SourcePath)) {
            return false;
        }

        return entry.Kind is not (FileOperationKind.Move or FileOperationKind.Rename or FileOperationKind.Copy)
            || !string.IsNullOrWhiteSpace(entry.DestinationPath);
    }

    private sealed class JournalFile {
        public int Version { get; set; }

        public List<JournalGroup> Groups { get; set; } = [];
    }
}
