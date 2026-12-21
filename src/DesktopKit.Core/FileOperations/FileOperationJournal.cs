using System.Text.Json;
using System.Text.Json.Serialization;

namespace CloudyWing.DesktopKit.Core;

internal sealed class JournalEntry {
    [JsonPropertyName("Id")]
    public Guid Id { get; set; }

    [JsonPropertyName("Kind")]
    public FileOperationKind Kind { get; set; }

    [JsonPropertyName("SourcePath")]
    public required string SourcePath { get; set; }

    [JsonPropertyName("DestinationPath")]
    public string? DestinationPath { get; set; }

    [JsonPropertyName("Status")]
    public FileOperationEntryStatus Status { get; set; }

    [JsonPropertyName("FailureReason")]
    public FileOperationFailureReason FailureReason { get; set; }

    // 資源回收筒的還原權杖，只存在紀錄檔，不出現在公開型別。
    [JsonPropertyName("RecycleToken")]
    public string? RecycleToken { get; set; }

    [JsonPropertyName("Fingerprint")]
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
    [JsonPropertyName("Id")]
    public Guid Id { get; set; }

    [JsonPropertyName("DisplayName")]
    public required string DisplayName { get; set; }

    [JsonPropertyName("CreatedAt")]
    public DateTimeOffset CreatedAt { get; set; }

    [JsonPropertyName("Entries")]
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

    // 紀錄檔的最外層鍵名，寫入與解析共用；混淆時屬性名稱會改變，因此不可由成員名稱推得。
    private const string VersionPropertyName = "Version";
    private const string GroupsPropertyName = "Groups";

    // 列舉寫入檔案的字串，以明確對照固定，不取自成員名稱；公開的列舉不加序列化屬性，避免影響 App 自己序列化這些列舉的結果。
    private static readonly (FileOperationKind Value, string Name)[] KindNames = [
        (FileOperationKind.Move, "Move"),
        (FileOperationKind.Rename, "Rename"),
        (FileOperationKind.Copy, "Copy"),
        (FileOperationKind.Delete, "Delete"),
        (FileOperationKind.CreateFolder, "CreateFolder")
    ];

    private static readonly (FileOperationEntryStatus Value, string Name)[] StatusNames = [
        (FileOperationEntryStatus.Done, "Done"),
        (FileOperationEntryStatus.Failed, "Failed"),
        (FileOperationEntryStatus.Undone, "Undone"),
        (FileOperationEntryStatus.NotUndoable, "NotUndoable"),
        (FileOperationEntryStatus.NotStarted, "NotStarted")
    ];

    private static readonly (FileOperationFailureReason Value, string Name)[] FailureReasonNames = [
        (FileOperationFailureReason.None, "None"),
        (FileOperationFailureReason.SourceMissing, "SourceMissing"),
        (FileOperationFailureReason.DestinationExists, "DestinationExists"),
        (FileOperationFailureReason.AccessDenied, "AccessDenied"),
        (FileOperationFailureReason.CrossVolumeFolderMove, "CrossVolumeFolderMove"),
        (FileOperationFailureReason.RecycleBinUnavailable, "RecycleBinUnavailable"),
        (FileOperationFailureReason.PermanentlyDeleted, "PermanentlyDeleted"),
        (FileOperationFailureReason.UserCancelled, "UserCancelled"),
        (FileOperationFailureReason.IOError, "IOError")
    ];

    private static readonly JsonSerializerOptions SerializerOptions = new() {
        WriteIndented = true,
        Converters = {
            new FixedNameEnumJsonConverter<FileOperationKind>(KindNames),
            new FixedNameEnumJsonConverter<FileOperationEntryStatus>(StatusNames),
            new FixedNameEnumJsonConverter<FileOperationFailureReason>(FailureReasonNames)
        }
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
            || !root.TryGetProperty(VersionPropertyName, out JsonElement version)
            || version.ValueKind != JsonValueKind.Number
            || version.GetInt32() != CurrentVersion
            || !root.TryGetProperty(GroupsPropertyName, out JsonElement groups)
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
        [JsonPropertyName(VersionPropertyName)]
        public int Version { get; set; }

        [JsonPropertyName(GroupsPropertyName)]
        public List<JournalGroup> Groups { get; set; } = [];
    }
}
