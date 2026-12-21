using System.Text;
using System.Text.Json;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.FileOperations;

/// <summary>
/// 以固定的 JSON 範本鎖定操作紀錄檔的格式；範本是既有檔案格式的基準，不隨成員名稱或混淆改變。
/// </summary>
[TestFixture]
public sealed class FileOperationJournalFormatTests {
    private const string Template = """
        {
          "Version": 1,
          "Groups": [
            {
              "Id": "00000064-0000-0000-0000-000000000000",
              "DisplayName": "\u6574\u7406\u4E0B\u8F09\u8CC7\u6599\u593E",
              "CreatedAt": "2026-12-17T10:30:15+08:00",
              "Entries": [
                {
                  "Id": "00000001-0000-0000-0000-000000000000",
                  "Kind": "Move",
                  "SourcePath": "C:\\data\\source0.txt",
                  "DestinationPath": "C:\\data\\target0.txt",
                  "Status": "Done",
                  "FailureReason": "None",
                  "RecycleToken": "token-0",
                  "Fingerprint": null
                },
                {
                  "Id": "00000002-0000-0000-0000-000000000000",
                  "Kind": "Rename",
                  "SourcePath": "C:\\data\\source1.txt",
                  "DestinationPath": "C:\\data\\target1.txt",
                  "Status": "Failed",
                  "FailureReason": "SourceMissing",
                  "RecycleToken": null,
                  "Fingerprint": {
                    "IsDirectory": false,
                    "Length": 1025,
                    "LastWriteTimeUtcTicks": 639000000000000001
                  }
                },
                {
                  "Id": "00000003-0000-0000-0000-000000000000",
                  "Kind": "Copy",
                  "SourcePath": "C:\\data\\source2.txt",
                  "DestinationPath": "C:\\data\\target2.txt",
                  "Status": "Undone",
                  "FailureReason": "DestinationExists",
                  "RecycleToken": null,
                  "Fingerprint": {
                    "IsDirectory": true,
                    "Length": 0,
                    "LastWriteTimeUtcTicks": 0
                  }
                },
                {
                  "Id": "00000004-0000-0000-0000-000000000000",
                  "Kind": "Delete",
                  "SourcePath": "C:\\data\\source3.txt",
                  "DestinationPath": null,
                  "Status": "NotUndoable",
                  "FailureReason": "AccessDenied",
                  "RecycleToken": "token-3",
                  "Fingerprint": null
                },
                {
                  "Id": "00000005-0000-0000-0000-000000000000",
                  "Kind": "CreateFolder",
                  "SourcePath": "C:\\data\\source4.txt",
                  "DestinationPath": "C:\\data\\target4.txt",
                  "Status": "NotStarted",
                  "FailureReason": "CrossVolumeFolderMove",
                  "RecycleToken": null,
                  "Fingerprint": {
                    "IsDirectory": false,
                    "Length": 1028,
                    "LastWriteTimeUtcTicks": 639000000000000004
                  }
                },
                {
                  "Id": "00000006-0000-0000-0000-000000000000",
                  "Kind": "Move",
                  "SourcePath": "C:\\data\\source5.txt",
                  "DestinationPath": "C:\\data\\target5.txt",
                  "Status": "Done",
                  "FailureReason": "RecycleBinUnavailable",
                  "RecycleToken": null,
                  "Fingerprint": {
                    "IsDirectory": true,
                    "Length": 0,
                    "LastWriteTimeUtcTicks": 0
                  }
                },
                {
                  "Id": "00000007-0000-0000-0000-000000000000",
                  "Kind": "Rename",
                  "SourcePath": "C:\\data\\source6.txt",
                  "DestinationPath": "C:\\data\\target6.txt",
                  "Status": "Failed",
                  "FailureReason": "PermanentlyDeleted",
                  "RecycleToken": "token-6",
                  "Fingerprint": null
                },
                {
                  "Id": "00000008-0000-0000-0000-000000000000",
                  "Kind": "Copy",
                  "SourcePath": "C:\\data\\source7.txt",
                  "DestinationPath": "C:\\data\\target7.txt",
                  "Status": "Undone",
                  "FailureReason": "UserCancelled",
                  "RecycleToken": null,
                  "Fingerprint": {
                    "IsDirectory": false,
                    "Length": 1031,
                    "LastWriteTimeUtcTicks": 639000000000000007
                  }
                },
                {
                  "Id": "00000009-0000-0000-0000-000000000000",
                  "Kind": "Delete",
                  "SourcePath": "C:\\data\\source8.txt",
                  "DestinationPath": "C:\\data\\target8.txt",
                  "Status": "NotUndoable",
                  "FailureReason": "IOError",
                  "RecycleToken": null,
                  "Fingerprint": {
                    "IsDirectory": true,
                    "Length": 0,
                    "LastWriteTimeUtcTicks": 0
                  }
                }
              ]
            }
          ]
        }
        """;

    [Test]
    public void Serialize_FixedGroup_MatchesTemplate() {
        byte[] content = FileOperationJournal.Serialize([CreateGroup()]);

        Assert.That(NormalizeLineEndings(Encoding.UTF8.GetString(content)), Is.EqualTo(Template));
    }

    [Test]
    public void Parse_Template_ReadsBackSameValues() {
        JournalGroup expected = CreateGroup();

        List<JournalGroup> groups = FileOperationJournal.Parse(Encoding.UTF8.GetBytes(Template), out int skippedGroups);

        Assert.That(skippedGroups, Is.Zero);
        Assert.That(groups, Has.Count.EqualTo(1));
        JournalGroup actual = groups[0];
        using (Assert.EnterMultipleScope()) {
            Assert.That(actual.Id, Is.EqualTo(expected.Id));
            Assert.That(actual.DisplayName, Is.EqualTo(expected.DisplayName));
            Assert.That(actual.CreatedAt, Is.EqualTo(expected.CreatedAt));
            Assert.That(actual.Entries, Has.Count.EqualTo(expected.Entries.Count));
        }

        for (int i = 0; i < expected.Entries.Count; i++) {
            JournalEntry expectedEntry = expected.Entries[i];
            JournalEntry actualEntry = actual.Entries[i];
            using (Assert.EnterMultipleScope()) {
                Assert.That(actualEntry.Id, Is.EqualTo(expectedEntry.Id));
                Assert.That(actualEntry.Kind, Is.EqualTo(expectedEntry.Kind));
                Assert.That(actualEntry.SourcePath, Is.EqualTo(expectedEntry.SourcePath));
                Assert.That(actualEntry.DestinationPath, Is.EqualTo(expectedEntry.DestinationPath));
                Assert.That(actualEntry.Status, Is.EqualTo(expectedEntry.Status));
                Assert.That(actualEntry.FailureReason, Is.EqualTo(expectedEntry.FailureReason));
                Assert.That(actualEntry.RecycleToken, Is.EqualTo(expectedEntry.RecycleToken));
                Assert.That(actualEntry.Fingerprint, Is.EqualTo(expectedEntry.Fingerprint));
            }
        }
    }

    [Test]
    public void Template_CoversEveryEnumValue() {
        using JsonDocument document = JsonDocument.Parse(Template);
        List<JsonElement> entries = document.RootElement.GetProperty("Groups")[0].GetProperty("Entries").EnumerateArray().ToList();

        // 每個列舉值實際寫出的字串必須恰好等於範本出現的字串；成員改名而寫出字串不變時，這項比對不受影響。
        using (Assert.EnterMultipleScope()) {
            Assert.That(
                entries.Select(entry => entry.GetProperty("Kind").GetString()).Distinct(),
                Is.EquivalentTo(Enum.GetValues<FileOperationKind>().Select(
                    kind => SerializeEntry(new JournalEntry { SourcePath = "x", Kind = kind }).GetProperty("Kind").GetString()
                ))
            );
            Assert.That(
                entries.Select(entry => entry.GetProperty("Status").GetString()).Distinct(),
                Is.EquivalentTo(Enum.GetValues<FileOperationEntryStatus>().Select(
                    status => SerializeEntry(new JournalEntry { SourcePath = "x", Status = status }).GetProperty("Status").GetString()
                ))
            );
            Assert.That(
                entries.Select(entry => entry.GetProperty("FailureReason").GetString()).Distinct(),
                Is.EquivalentTo(Enum.GetValues<FileOperationFailureReason>().Select(
                    reason => SerializeEntry(new JournalEntry { SourcePath = "x", FailureReason = reason }).GetProperty("FailureReason").GetString()
                ))
            );
        }
    }

    [Test]
    public void Parse_EnumNamesInDifferentCaseOrAsIntegers_ReadsSameValues() {
        string json = """
            { "Version": 1, "Groups": [ {
              "Id": "00000064-0000-0000-0000-000000000000", "DisplayName": "g", "CreatedAt": "2026-12-17T10:30:15+08:00",
              "Entries": [
                { "Id": "00000001-0000-0000-0000-000000000000", "Kind": "move", "SourcePath": "a", "DestinationPath": "b",
                  "Status": "UNDONE", "FailureReason": "ioerror" },
                { "Id": "00000002-0000-0000-0000-000000000000", "Kind": 3, "SourcePath": "a",
                  "Status": 4, "FailureReason": 2 }
              ] } ] }
            """;

        JournalGroup group = FileOperationJournal.Parse(Encoding.UTF8.GetBytes(json), out int skipped).Single();

        using (Assert.EnterMultipleScope()) {
            Assert.That(skipped, Is.Zero);
            Assert.That(group.Entries[0].Kind, Is.EqualTo(FileOperationKind.Move));
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Undone));
            Assert.That(group.Entries[0].FailureReason, Is.EqualTo(FileOperationFailureReason.IOError));
            Assert.That(group.Entries[1].Kind, Is.EqualTo(FileOperationKind.Delete));
            Assert.That(group.Entries[1].Status, Is.EqualTo(FileOperationEntryStatus.NotStarted));
            Assert.That(group.Entries[1].FailureReason, Is.EqualTo(FileOperationFailureReason.DestinationExists));
        }
    }

    [TestCase("\"Kind\": \"Teleport\"")]
    [TestCase("\"Kind\": true")]
    [TestCase("\"Kind\": null")]
    [TestCase("\"Kind\": 1.5")]
    [TestCase("\"Status\": \"\"")]
    [TestCase("\"FailureReason\": {}")]
    public void Parse_UnrecognizedEnumValue_SkipsGroupAsBefore(string badProperty) {
        string json = $$"""
            { "Version": 1, "Groups": [ {
              "Id": "00000064-0000-0000-0000-000000000000", "DisplayName": "g", "CreatedAt": "2026-12-17T10:30:15+08:00",
              "Entries": [
                { "Id": "00000001-0000-0000-0000-000000000000", "SourcePath": "a", "DestinationPath": "b", {{badProperty}} }
              ] } ] }
            """;

        List<JournalGroup> groups = FileOperationJournal.Parse(Encoding.UTF8.GetBytes(json), out int skipped);

        using (Assert.EnterMultipleScope()) {
            Assert.That(groups, Is.Empty);
            Assert.That(skipped, Is.EqualTo(1));
        }
    }

    private static JsonElement SerializeEntry(JournalEntry entry) {
        JournalGroup group = new() { Id = Guid.NewGuid(), DisplayName = "g", Entries = [entry] };
        using JsonDocument document = JsonDocument.Parse(FileOperationJournal.Serialize([group]));
        return document.RootElement.GetProperty("Groups")[0].GetProperty("Entries")[0].Clone();
    }

    private static string NormalizeLineEndings(string text) {
        return text.Replace("\r\n", "\n");
    }

    private static JournalGroup CreateGroup() {
        FileOperationKind[] kinds = Enum.GetValues<FileOperationKind>();
        FileOperationEntryStatus[] statuses = Enum.GetValues<FileOperationEntryStatus>();
        FileOperationFailureReason[] reasons = Enum.GetValues<FileOperationFailureReason>();
        List<JournalEntry> entries = [];
        for (int i = 0; i < reasons.Length; i++) {
            FileOperationKind kind = kinds[i % kinds.Length];
            // 搬移、重新命名與複製必須有目的路徑，否則 Parse 會把整個群組視為損毀。
            bool needsDestination = kind is FileOperationKind.Move or FileOperationKind.Rename or FileOperationKind.Copy;
            entries.Add(new JournalEntry {
                Id = new Guid(i + 1, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0]),
                Kind = kind,
                SourcePath = $@"C:\data\source{i}.txt",
                DestinationPath = needsDestination || i % 2 == 0 ? $@"C:\data\target{i}.txt" : null,
                Status = statuses[i % statuses.Length],
                FailureReason = reasons[i],
                RecycleToken = i % 3 == 0 ? $"token-{i}" : null,
                Fingerprint = (i % 3) switch {
                    1 => new FileFingerprint { IsDirectory = false, Length = 1024 + i, LastWriteTimeUtcTicks = 639000000000000000 + i },
                    2 => new FileFingerprint { IsDirectory = true },
                    _ => null
                }
            });
        }

        return new JournalGroup {
            Id = new Guid(100, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0]),
            DisplayName = "整理下載資料夾",
            CreatedAt = new DateTimeOffset(2026, 12, 17, 10, 30, 15, TimeSpan.FromHours(8)),
            Entries = entries
        };
    }
}
