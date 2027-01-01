using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.FileOperations;

[TestFixture]
public sealed class FileOperationServiceTests {
    private string workDirectory = null!;
    private string dataDirectory = null!;
    private string demoDirectory = null!;
    private AtomicFileStore store = null!;
    private FakeRecycleBin recycleBin = null!;
    private FakeTimeProvider timeProvider = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        dataDirectory = Path.Combine(workDirectory, "data");
        demoDirectory = Path.Combine(workDirectory, "demo");
        Directory.CreateDirectory(dataDirectory);
        Directory.CreateDirectory(demoDirectory);
        store = new AtomicFileStore(dataDirectory);
        recycleBin = new FakeRecycleBin(Path.Combine(workDirectory, "bin"));
        timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 3, 1, 8, 0, 0, TimeSpan.Zero));
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, true);
    }

    [Test]
    public async Task ExecuteAsync_MoveThenUndoGroup_MovesFileBackAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        string destination = Path.Combine(demoDirectory, "moved.txt");

        FileOperationGroup group = await service.ExecuteAsync(Request("移動", FileOperation.Move(source, destination)));
        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(undo.RestoredCount, Is.EqualTo(1));
            Assert.That(undo.Skipped, Is.Empty);
            Assert.That(File.ReadAllText(source), Is.EqualTo("alpha"));
            Assert.That(File.Exists(destination), Is.False);
            Assert.That(service.GetHistory()[0].Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Undone));
        }
    }

    [Test]
    public async Task ExecuteAsync_RenameThenUndo_RestoresOriginalNameAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");

        FileOperationGroup group = await service.ExecuteAsync(Request("改名", FileOperation.Rename(source, "b.txt")));
        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].DestinationPath, Is.EqualTo(Path.Combine(demoDirectory, "b.txt")));
            Assert.That(undo.RestoredCount, Is.EqualTo(1));
            Assert.That(File.Exists(source), Is.True);
            Assert.That(File.Exists(Path.Combine(demoDirectory, "b.txt")), Is.False);
        }
    }

    [Test]
    public async Task ExecuteAsync_CopyThenUndo_RecyclesTheCopyAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        string copy = Path.Combine(demoDirectory, "copy.txt");

        FileOperationGroup group = await service.ExecuteAsync(Request("複製", FileOperation.Copy(source, copy)));
        bool existedAfterCopy = File.Exists(copy);
        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(existedAfterCopy, Is.True);
            Assert.That(undo.RestoredCount, Is.EqualTo(1));
            Assert.That(File.Exists(copy), Is.False);
            Assert.That(File.ReadAllText(source), Is.EqualTo("alpha"));
            Assert.That(recycleBin.RecycleCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task ExecuteAsync_CopyFolder_CopiesTreeRecursivelyAsync() {
        FileOperationService service = CreateService();
        string folder = Path.Combine(demoDirectory, "tree");
        Directory.CreateDirectory(Path.Combine(folder, "inner"));
        File.WriteAllText(Path.Combine(folder, "inner", "x.txt"), "x");
        string copy = Path.Combine(demoDirectory, "tree-copy");

        FileOperationGroup group = await service.ExecuteAsync(Request("複製資料夾", FileOperation.Copy(folder, copy)));

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(File.ReadAllText(Path.Combine(copy, "inner", "x.txt")), Is.EqualTo("x"));
        }
    }

    [Test]
    public async Task ExecuteAsync_CopyFolderFailsHalfway_RemovesOnlyWhatItCreatedAsync() {
        FileOperationService service = CreateService();
        string folder = Path.Combine(demoDirectory, "tree");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "a.txt"), "a");
        string locked = Path.Combine(folder, "z-locked.txt");
        File.WriteAllText(locked, "z");
        string copy = Path.Combine(demoDirectory, "tree-copy");

        FileOperationGroup group;
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None)) {
            group = await service.ExecuteAsync(Request("複製資料夾", FileOperation.Copy(folder, copy)));
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Failed));
            Assert.That(group.Entries[0].FailureReason, Is.EqualTo(FileOperationFailureReason.IOError));
            Assert.That(Directory.Exists(copy), Is.False);
            Assert.That(File.Exists(Path.Combine(folder, "a.txt")), Is.True);
        }
    }

    [Test]
    public async Task ExecuteAsync_CopyFolderWithReadOnlyFileFailsHalfway_LeavesNoCopyBehindAsync() {
        FileOperationService service = CreateService();
        string folder = Path.Combine(demoDirectory, "tree");
        Directory.CreateDirectory(folder);
        string readOnly = Path.Combine(folder, "a-readonly.txt");
        File.WriteAllText(readOnly, "a");
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);
        string locked = Path.Combine(folder, "z-locked.txt");
        File.WriteAllText(locked, "z");
        string copy = Path.Combine(demoDirectory, "tree-copy");

        FileOperationGroup group;
        try {
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None)) {
                group = await service.ExecuteAsync(Request("複製資料夾", FileOperation.Copy(folder, copy)));
            }

            using (Assert.EnterMultipleScope()) {
                Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Failed));
                Assert.That(group.Entries[0].FailureReason, Is.EqualTo(FileOperationFailureReason.IOError));
                Assert.That(File.Exists(Path.Combine(copy, "a-readonly.txt")), Is.False);
                Assert.That(Directory.Exists(copy), Is.False);
                Assert.That(File.Exists(readOnly), Is.True);
            }
        } finally {
            File.SetAttributes(readOnly, FileAttributes.Normal);
        }
    }

    [Test]
    public async Task ExecuteAsync_CopyFolderIntoItself_FailsWithIOErrorAsync() {
        FileOperationService service = CreateService();
        string folder = Path.Combine(demoDirectory, "tree");
        Directory.CreateDirectory(folder);

        FileOperationGroup group = await service.ExecuteAsync(
            Request("複製到自己底下", FileOperation.Copy(folder, Path.Combine(folder, "nested")))
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Failed));
            Assert.That(group.Entries[0].FailureReason, Is.EqualTo(FileOperationFailureReason.IOError));
            Assert.That(Directory.Exists(Path.Combine(folder, "nested")), Is.False);
        }
    }

    [Test]
    public async Task ExecuteAsync_DeleteThenUndo_RestoresFromRecycleBinAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");

        FileOperationGroup group = await service.ExecuteAsync(Request("刪除", FileOperation.Delete(source)));
        bool deleted = !File.Exists(source);
        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(deleted, Is.True);
            Assert.That(undo.RestoredCount, Is.EqualTo(1));
            Assert.That(File.ReadAllText(source), Is.EqualTo("alpha"));
        }
    }

    [Test]
    public async Task ExecuteAsync_CreateFolderThenUndo_RemovesEmptyFolderAsync() {
        FileOperationService service = CreateService();
        string folder = Path.Combine(demoDirectory, "new");

        FileOperationGroup group = await service.ExecuteAsync(Request("建立", FileOperation.CreateFolder(folder)));
        bool created = Directory.Exists(folder);
        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(created, Is.True);
            Assert.That(undo.RestoredCount, Is.EqualTo(1));
            Assert.That(Directory.Exists(folder), Is.False);
        }
    }

    [Test]
    public async Task UndoGroupAsync_CreateFolderNoLongerEmpty_SkipsWithFolderNotEmptyAsync() {
        FileOperationService service = CreateService();
        string folder = Path.Combine(demoDirectory, "new");
        FileOperationGroup group = await service.ExecuteAsync(Request("建立", FileOperation.CreateFolder(folder)));
        File.WriteAllText(Path.Combine(folder, "keep.txt"), "keep");

        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(undo.RestoredCount, Is.Zero);
            Assert.That(undo.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.FolderNotEmpty));
            Assert.That(File.Exists(Path.Combine(folder, "keep.txt")), Is.True);
        }
    }

    [Test]
    public async Task UndoGroupAsync_MultipleOperations_UndoesInReverseOrderAsync() {
        FileOperationService service = CreateService();
        string folder = Path.Combine(demoDirectory, "box");
        string source = Demo("a.txt", "alpha");
        string inside = Path.Combine(folder, "a.txt");

        FileOperationGroup group = await service.ExecuteAsync(Request(
            "建立並搬入",
            FileOperation.CreateFolder(folder),
            FileOperation.Move(source, inside)
        ));
        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.SucceededCount, Is.EqualTo(2));
            Assert.That(undo.RestoredCount, Is.EqualTo(2));
            Assert.That(undo.Skipped, Is.Empty);
            Assert.That(File.ReadAllText(source), Is.EqualTo("alpha"));
            Assert.That(Directory.Exists(folder), Is.False);
        }
    }

    [Test]
    public async Task UndoEntryAsync_OneOfTwoEntries_UndoesOnlyThatEntryAsync() {
        FileOperationService service = CreateService();
        string first = Demo("a.txt", "a");
        string second = Demo("b.txt", "b");
        string movedFirst = Path.Combine(demoDirectory, "a2.txt");
        string movedSecond = Path.Combine(demoDirectory, "b2.txt");
        FileOperationGroup group = await service.ExecuteAsync(Request(
            "兩筆搬移",
            FileOperation.Move(first, movedFirst),
            FileOperation.Move(second, movedSecond)
        ));

        FileUndoResult undo = await service.UndoEntryAsync(group.Id, group.Entries[1].Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(undo.RestoredCount, Is.EqualTo(1));
            Assert.That(File.Exists(second), Is.True);
            Assert.That(File.Exists(movedFirst), Is.True);
            Assert.That(service.GetHistory()[0].Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(service.GetHistory()[0].Entries[1].Status, Is.EqualTo(FileOperationEntryStatus.Undone));
        }
    }

    [Test]
    public async Task UndoEntryAsync_AlreadyUndone_SkipsWithAlreadyUndoneAsync() {
        FileOperationService service = CreateService();
        FileOperationGroup group = await service.ExecuteAsync(Request(
            "移動",
            FileOperation.Move(Demo("a.txt", "a"), Path.Combine(demoDirectory, "b.txt"))
        ));
        await service.UndoGroupAsync(group.Id);

        FileUndoResult second = await service.UndoEntryAsync(group.Id, group.Entries[0].Id);

        Assert.That(second.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.AlreadyUndone));
    }

    [Test]
    public async Task UndoGroupAsync_OriginalPathOccupied_SkipsAndKeepsBothFilesAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        string destination = Path.Combine(demoDirectory, "moved.txt");
        FileOperationGroup group = await service.ExecuteAsync(Request("移動", FileOperation.Move(source, destination)));
        File.WriteAllText(source, "occupant");

        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(undo.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.OriginalPathOccupied));
            Assert.That(File.ReadAllText(source), Is.EqualTo("occupant"));
            Assert.That(File.ReadAllText(destination), Is.EqualTo("alpha"));
        }
    }

    [Test]
    public async Task UndoGroupAsync_ResultModified_SkipsWithTargetChangedAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        string destination = Path.Combine(demoDirectory, "moved.txt");
        FileOperationGroup group = await service.ExecuteAsync(Request("移動", FileOperation.Move(source, destination)));
        File.WriteAllText(destination, "edited after move");

        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(undo.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.TargetChanged));
            Assert.That(File.ReadAllText(destination), Is.EqualTo("edited after move"));
            Assert.That(File.Exists(source), Is.False);
        }
    }

    [Test]
    public async Task UndoGroupAsync_ResultDeleted_SkipsWithTargetMissingAsync() {
        FileOperationService service = CreateService();
        string destination = Path.Combine(demoDirectory, "moved.txt");
        FileOperationGroup group = await service.ExecuteAsync(Request(
            "移動",
            FileOperation.Move(Demo("a.txt", "alpha"), destination)
        ));
        File.Delete(destination);

        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        Assert.That(undo.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.TargetMissing));
    }

    [Test]
    public async Task ExecuteAsync_DestinationExists_FailsWithoutOverwritingAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        string existing = Demo("b.txt", "beta");

        FileOperationGroup group = await service.ExecuteAsync(Request(
            "搬移與複製到既有檔案",
            FileOperation.Move(source, existing),
            FileOperation.Copy(source, existing)
        ));

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries.Select(entry => entry.FailureReason), Is.All.EqualTo(FileOperationFailureReason.DestinationExists));
            Assert.That(File.ReadAllText(existing), Is.EqualTo("beta"));
            Assert.That(File.ReadAllText(source), Is.EqualTo("alpha"));
        }
    }

    [Test]
    public async Task ExecuteAsync_PartialFailure_CountsSucceededAndFailedAsync() {
        FileOperationService service = CreateService();
        string missing = Path.Combine(demoDirectory, "missing.txt");

        FileOperationGroup group = await service.ExecuteAsync(Request(
            "部分失敗",
            FileOperation.Move(Demo("a.txt", "a"), Path.Combine(demoDirectory, "a2.txt")),
            FileOperation.Move(missing, Path.Combine(demoDirectory, "m2.txt")),
            FileOperation.CreateFolder(Path.Combine(demoDirectory, "dir"))
        ));
        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.SucceededCount, Is.EqualTo(2));
            Assert.That(group.FailedCount, Is.EqualTo(1));
            Assert.That(group.Entries[1].FailureReason, Is.EqualTo(FileOperationFailureReason.SourceMissing));
            Assert.That(undo.RestoredCount, Is.EqualTo(2));
            Assert.That(undo.Skipped, Is.Empty);
        }
    }

    [Test]
    public async Task ExecuteAsync_MoveToMissingParent_FailsWithIOErrorAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "a");

        FileOperationGroup group = await service.ExecuteAsync(Request(
            "搬到不存在的資料夾",
            FileOperation.Move(source, Path.Combine(demoDirectory, "nope", "a.txt"))
        ));

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].FailureReason, Is.EqualTo(FileOperationFailureReason.IOError));
            Assert.That(File.Exists(source), Is.True);
        }
    }

    [Test]
    public async Task ExecuteAsync_DeletePermanentlyDeleted_IsNotUndoableAsync() {
        FileOperationService service = CreateService();
        recycleBin.ForcedStatus = RecycleStatus.PermanentlyDeleted;
        string source = Demo("a.txt", "a");

        FileOperationGroup group = await service.ExecuteAsync(Request("刪除", FileOperation.Delete(source)));
        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.NotUndoable));
            Assert.That(group.Entries[0].FailureReason, Is.EqualTo(FileOperationFailureReason.PermanentlyDeleted));
            Assert.That(group.SucceededCount, Is.EqualTo(1));
            Assert.That(undo.RestoredCount, Is.Zero);
            Assert.That(undo.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.NotUndoable));
        }
    }

    [Test]
    public async Task ExecuteAsync_DeleteCancelled_FailsWithUserCancelledAndKeepsFileAsync() {
        FileOperationService service = CreateService();
        recycleBin.ForcedStatus = RecycleStatus.Cancelled;
        string source = Demo("a.txt", "a");

        FileOperationGroup group = await service.ExecuteAsync(Request("刪除", FileOperation.Delete(source)));

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Failed));
            Assert.That(group.Entries[0].FailureReason, Is.EqualTo(FileOperationFailureReason.UserCancelled));
            Assert.That(File.Exists(source), Is.True);
        }
    }

    [Test]
    public async Task ExecuteAsync_DeleteWithoutRecycleBin_FailsWithRecycleBinUnavailableAsync() {
        FileOperationService service = new(store, new FileOperationHistoryOptions(), null, timeProvider);
        string source = Demo("a.txt", "a");

        FileOperationGroup group = await service.ExecuteAsync(Request("刪除", FileOperation.Delete(source)));

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].FailureReason, Is.EqualTo(FileOperationFailureReason.RecycleBinUnavailable));
            Assert.That(File.Exists(source), Is.True);
        }
    }

    [Test]
    public async Task UndoGroupAsync_DeleteRestoreOriginalPathOccupied_SkipsAndKeepsOccupantAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        FileOperationGroup group = await service.ExecuteAsync(Request("刪除", FileOperation.Delete(source)));
        File.WriteAllText(source, "occupant");

        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(undo.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.OriginalPathOccupied));
            Assert.That(File.ReadAllText(source), Is.EqualTo("occupant"));
        }
    }

    [Test]
    public async Task UndoGroupAsync_DeleteRestoreOccupiedAndItemSentBack_UpdatesTokenSoLaterUndoRestoresAsync() {
        recycleBin.ReissueTokenWhenOccupied = true;
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        FileOperationGroup group = await service.ExecuteAsync(Request("刪除", FileOperation.Delete(source)));
        File.WriteAllText(source, "occupant");

        FileUndoResult first = await service.UndoGroupAsync(group.Id);
        File.Delete(source);
        FileOperationService afterRestart = CreateService();
        FileUndoResult second = await afterRestart.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.OriginalPathOccupied));
            Assert.That(second.RestoredCount, Is.EqualTo(1));
            Assert.That(second.Skipped, Is.Empty);
            Assert.That(File.ReadAllText(source), Is.EqualTo("alpha"));
        }
    }

    [Test]
    public async Task UndoGroupAsync_DeleteRestoreOccupiedWithoutNewToken_KeepsEntryUndoableLaterAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        FileOperationGroup group = await service.ExecuteAsync(Request("刪除", FileOperation.Delete(source)));
        File.WriteAllText(source, "occupant");

        FileUndoResult first = await service.UndoGroupAsync(group.Id);
        File.Delete(source);
        FileUndoResult second = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.OriginalPathOccupied));
            Assert.That(second.RestoredCount, Is.EqualTo(1));
            Assert.That(File.ReadAllText(source), Is.EqualTo("alpha"));
        }
    }

    [Test]
    public async Task UndoGroupAsync_DeleteRestoreRecycleBinEmptied_SkipsWithNotFoundAsync() {
        FileOperationService service = CreateService();
        FileOperationGroup group = await service.ExecuteAsync(Request("刪除", FileOperation.Delete(Demo("a.txt", "a"))));
        recycleBin.Empty();

        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        Assert.That(undo.Skipped.Single().Reason, Is.EqualTo(FileUndoSkipReason.NotFound));
    }

    [Test]
    public async Task GetHistory_NewServiceInstance_LoadsPersistedJournalAndCanUndoAsync() {
        FileOperationService first = CreateService();
        string source = Demo("a.txt", "alpha");
        string destination = Path.Combine(demoDirectory, "moved.txt");
        FileOperationGroup group = await first.ExecuteAsync(Request("移動", FileOperation.Move(source, destination)));
        FileOperationGroup deleted = await first.ExecuteAsync(Request("刪除", FileOperation.Delete(Demo("d.txt", "d"))));

        FileOperationService restarted = CreateService();
        IReadOnlyList<FileOperationGroup> history = restarted.GetHistory();
        FileUndoResult undoMove = await restarted.UndoGroupAsync(group.Id);
        FileUndoResult undoDelete = await restarted.UndoGroupAsync(deleted.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(history.Select(item => item.Id), Is.EqualTo(new[] { deleted.Id, group.Id }));
            Assert.That(undoMove.RestoredCount, Is.EqualTo(1));
            Assert.That(undoDelete.RestoredCount, Is.EqualTo(1));
            Assert.That(File.ReadAllText(source), Is.EqualTo("alpha"));
            Assert.That(File.ReadAllText(Path.Combine(demoDirectory, "d.txt")), Is.EqualTo("d"));
        }
    }

    [Test]
    public async Task ExecuteAsync_FiftyFirstGroup_KeepsNewestFiftyAsync() {
        FileOperationService service = CreateService();
        Guid firstId = Guid.Empty;
        for (int i = 0; i < 51; i++) {
            FileOperationGroup group = await service.ExecuteAsync(Request($"建立 {i}", FileOperation.CreateFolder(Path.Combine(demoDirectory, $"f{i}"))));
            if (i == 0) {
                firstId = group.Id;
            }
        }

        IReadOnlyList<FileOperationGroup> history = service.GetHistory();
        IReadOnlyList<FileOperationGroup> reloaded = CreateService().GetHistory();

        using (Assert.EnterMultipleScope()) {
            Assert.That(history, Has.Count.EqualTo(50));
            Assert.That(history.Select(item => item.Id), Does.Not.Contain(firstId));
            Assert.That(history[0].DisplayName, Is.EqualTo("建立 50"));
            Assert.That(reloaded, Has.Count.EqualTo(50));
        }
    }

    [Test]
    public async Task GetHistory_GroupsOlderThanMaxAge_AreRemovedOnLoadAsync() {
        FileOperationService service = CreateService();
        await service.ExecuteAsync(Request("舊的", FileOperation.CreateFolder(Path.Combine(demoDirectory, "old"))));
        timeProvider.Advance(TimeSpan.FromDays(31));
        await service.ExecuteAsync(Request("新的", FileOperation.CreateFolder(Path.Combine(demoDirectory, "new"))));

        IReadOnlyList<FileOperationGroup> history = CreateService().GetHistory();

        Assert.That(history.Select(item => item.DisplayName), Is.EqualTo(new[] { "新的" }));
    }

    [Test]
    public async Task GetHistory_CorruptJournal_StartsEmptyAndKeepsCorruptCopyAsync() {
        await store.WriteAsync("file-operations.json", Encoding.UTF8.GetBytes("{ not json"));
        FileOperationService service = CreateService();

        IReadOnlyList<FileOperationGroup> history = service.GetHistory();
        FileOperationGroup group = await service.ExecuteAsync(Request("建立", FileOperation.CreateFolder(Path.Combine(demoDirectory, "x"))));

        using (Assert.EnterMultipleScope()) {
            Assert.That(history, Is.Empty);
            Assert.That(Directory.GetFiles(dataDirectory, "file-operations.json.corrupt-*"), Has.Length.EqualTo(1));
            Assert.That(CreateService().GetHistory().Single().Id, Is.EqualTo(group.Id));
        }
    }

    [Test]
    public async Task GetHistory_OneBrokenGroup_SkipsOnlyThatGroupAsync() {
        FileOperationService service = CreateService();
        FileOperationGroup kept = await service.ExecuteAsync(Request("保留", FileOperation.CreateFolder(Path.Combine(demoDirectory, "x"))));
        string json = File.ReadAllText(Path.Combine(dataDirectory, "file-operations.json"));
        string broken = json.Replace("\"Groups\": [", "\"Groups\": [ { \"Id\": \"not-a-guid\" },", StringComparison.Ordinal);
        await store.WriteAsync("file-operations.json", Encoding.UTF8.GetBytes(broken));

        IReadOnlyList<FileOperationGroup> history = CreateService().GetHistory();

        Assert.That(history.Select(item => item.Id), Is.EqualTo(new[] { kept.Id }));
    }

    [Test]
    public async Task GetHistory_JournalInVersionOneFormat_LoadsEveryPublicFieldAsync() {
        // 紀錄檔的內容是手寫的版本 1 格式，不是由服務寫出，用來證明既有的紀錄檔仍能讀入。
        string json = """
            {
              "Version": 1,
              "Groups": [
                {
                  "Id": "11111111-1111-1111-1111-111111111111",
                  "DisplayName": "刪除與移動",
                  "CreatedAt": "2026-03-01T07:30:00+00:00",
                  "Entries": [
                    {
                      "Id": "22222222-2222-2222-2222-222222222222",
                      "Kind": "Move",
                      "SourcePath": "D:\\demo\\a.txt",
                      "DestinationPath": "D:\\demo\\b.txt",
                      "Status": "Done",
                      "FailureReason": "None",
                      "RecycleToken": null,
                      "Fingerprint": null
                    },
                    {
                      "Id": "33333333-3333-3333-3333-333333333333",
                      "Kind": "Delete",
                      "SourcePath": "D:\\demo\\c.txt",
                      "DestinationPath": null,
                      "Status": "Failed",
                      "FailureReason": "AccessDenied",
                      "RecycleToken": "AAEC",
                      "Fingerprint": null
                    }
                  ]
                }
              ]
            }
            """;
        await store.WriteAsync("file-operations.json", Encoding.UTF8.GetBytes(json));

        FileOperationGroup group = CreateService().GetHistory().Single();

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Id, Is.EqualTo(Guid.Parse("11111111-1111-1111-1111-111111111111")));
            Assert.That(group.DisplayName, Is.EqualTo("刪除與移動"));
            Assert.That(group.CreatedAt, Is.EqualTo(new DateTimeOffset(2026, 3, 1, 7, 30, 0, TimeSpan.Zero)));
            Assert.That(group.Entries, Has.Count.EqualTo(2));
            Assert.That(group.SucceededCount, Is.EqualTo(1));
            Assert.That(group.FailedCount, Is.EqualTo(1));
            Assert.That(group.Entries[0].Id, Is.EqualTo(Guid.Parse("22222222-2222-2222-2222-222222222222")));
            Assert.That(group.Entries[0].Kind, Is.EqualTo(FileOperationKind.Move));
            Assert.That(group.Entries[0].SourcePath, Is.EqualTo(@"D:\demo\a.txt"));
            Assert.That(group.Entries[0].DestinationPath, Is.EqualTo(@"D:\demo\b.txt"));
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(group.Entries[0].FailureReason, Is.EqualTo(FileOperationFailureReason.None));
            Assert.That(group.Entries[1].Kind, Is.EqualTo(FileOperationKind.Delete));
            Assert.That(group.Entries[1].DestinationPath, Is.Null);
            Assert.That(group.Entries[1].Status, Is.EqualTo(FileOperationEntryStatus.Failed));
            Assert.That(group.Entries[1].FailureReason, Is.EqualTo(FileOperationFailureReason.AccessDenied));
        }
    }

    [TestCase("", "D:/demo/b.txt")]
    [TestCase("   ", "D:/demo/b.txt")]
    [TestCase("D:/demo/a.txt", "")]
    [TestCase("D:/demo/a.txt", "  ")]
    public async Task GetHistory_EntryWithBlankPath_SkipsOnlyThatGroupAsync(string sourcePath, string destinationPath) {
        FileOperationService service = CreateService();
        FileOperationGroup kept = await service.ExecuteAsync(Request("保留", FileOperation.CreateFolder(Path.Combine(demoDirectory, "x"))));
        string json = File.ReadAllText(Path.Combine(dataDirectory, "file-operations.json"));
        string brokenGroup = """
            {
              "Id": "11111111-1111-1111-1111-111111111111",
              "DisplayName": "損毀",
              "CreatedAt": "2026-03-01T07:30:00+00:00",
              "Entries": [
                {
                  "Id": "22222222-2222-2222-2222-222222222222",
                  "Kind": "Move",
                  "SourcePath": "{SOURCE}",
                  "DestinationPath": "{DESTINATION}",
                  "Status": "Done",
                  "FailureReason": "None"
                }
              ]
            },
            """.Replace("{SOURCE}", sourcePath, StringComparison.Ordinal).Replace("{DESTINATION}", destinationPath, StringComparison.Ordinal);
        string broken = json.Replace("\"Groups\": [", "\"Groups\": [" + brokenGroup, StringComparison.Ordinal);
        await store.WriteAsync("file-operations.json", Encoding.UTF8.GetBytes(broken));

        IReadOnlyList<FileOperationGroup> history = CreateService().GetHistory();

        Assert.That(history.Select(item => item.Id), Is.EqualTo(new[] { kept.Id }));
    }

    [Test]
    public async Task ClearHistoryAsync_RemovesJournalOnlyAndLeavesFilesAsync() {
        FileOperationService service = CreateService();
        string destination = Path.Combine(demoDirectory, "moved.txt");
        await service.ExecuteAsync(Request("移動", FileOperation.Move(Demo("a.txt", "alpha"), destination)));
        int changes = 0;
        service.HistoryChanged += (_, _) => changes++;

        await service.ClearHistoryAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.GetHistory(), Is.Empty);
            Assert.That(CreateService().GetHistory(), Is.Empty);
            Assert.That(File.ReadAllText(destination), Is.EqualTo("alpha"));
            Assert.That(changes, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task ExecuteAsync_CancelledMidway_MarksRemainingNotStartedAndPersistsAsync() {
        FileOperationService service = CreateService();
        using CancellationTokenSource cancellation = new();
        recycleBin.AfterRecycle = cancellation.Cancel;
        string folder = Path.Combine(demoDirectory, "x");

        OperationCanceledException? thrown = await Assert.CatchAsync<OperationCanceledException>(async () => await service.ExecuteAsync(
            Request("取消", FileOperation.Delete(Demo("a.txt", "a")), FileOperation.CreateFolder(folder)),
            cancellation.Token
        ));
        FileOperationGroup persisted = CreateService().GetHistory().Single();

        using (Assert.EnterMultipleScope()) {
            Assert.That(thrown, Is.Not.Null);
            Assert.That(Directory.Exists(folder), Is.False);
            Assert.That(persisted.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(persisted.Entries[1].Status, Is.EqualTo(FileOperationEntryStatus.NotStarted));
        }
    }

    [Test]
    public async Task ExecuteAsync_TokenAlreadyCanceled_AddsNoGroupAsync() {
        FileOperationService service = CreateService();
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();
        int raised = 0;
        service.HistoryChanged += (_, _) => raised++;

        FileOperationGroup? canceledGroup = await ExecuteAndFindCanceledGroupAsync(
            service,
            Request("取消", FileOperation.CreateFolder(Path.Combine(demoDirectory, "x"))),
            cancellation.Token
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(canceledGroup, Is.Null);
            Assert.That(service.GetHistory(), Is.Empty);
            Assert.That(raised, Is.Zero);
        }
    }

    [Test]
    public async Task ExecuteAsync_CanceledBeforeFirstEntry_RecordsGroupWithAllEntriesNotStartedAsync() {
        using CancellationTokenSource cancellation = new();

        // 建立時間在取得執行權之後、第一項開始之前讀取，藉此在這個時點取消。
        CancelingTimeProvider cancelingTime = new(cancellation);
        FileOperationService service = new(store, new FileOperationHistoryOptions(), recycleBin, cancelingTime);
        string folder = Path.Combine(demoDirectory, "x");

        // 載入紀錄時也會讀取時間，先載入完成再啟用取消。
        service.GetHistory();
        cancelingTime.IsArmed = true;

        FileOperationGroup? canceledGroup = await ExecuteAndFindCanceledGroupAsync(
            service,
            Request("取消", FileOperation.CreateFolder(folder)),
            cancellation.Token
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(canceledGroup!.Entries.Select(entry => entry.Status), Is.All.EqualTo(FileOperationEntryStatus.NotStarted));
            Assert.That(canceledGroup.UndoableCount, Is.Zero);
            Assert.That(Directory.Exists(folder), Is.False);
        }
    }

    [Test]
    public async Task ExecuteAsync_CanceledMidway_FoundGroupCanBeUndoneAsync() {
        FileOperationService service = CreateService();
        await service.ExecuteAsync(Request("先前", FileOperation.CreateFolder(Path.Combine(demoDirectory, "earlier"))));
        using CancellationTokenSource cancellation = new();
        recycleBin.AfterRecycle = cancellation.Cancel;
        string moved = Demo("a.txt", "a");
        string deleted = Demo("b.txt", "b");
        string destination = Path.Combine(demoDirectory, "moved.txt");

        FileOperationGroup? canceledGroup = await ExecuteAndFindCanceledGroupAsync(
            service,
            Request(
                "取消",
                FileOperation.Move(moved, destination),
                FileOperation.Delete(deleted),
                FileOperation.CreateFolder(Path.Combine(demoDirectory, "x"))
            ),
            cancellation.Token
        );
        recycleBin.AfterRecycle = null;

        FileOperationEntryStatus[] statuses = [.. canceledGroup!.Entries.Select(entry => entry.Status)];
        await service.UndoGroupAsync(canceledGroup.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(canceledGroup.DisplayName, Is.EqualTo("取消"));
            Assert.That(statuses, Is.EqualTo(new[] {
                FileOperationEntryStatus.Done,
                FileOperationEntryStatus.Done,
                FileOperationEntryStatus.NotStarted
            }));
            Assert.That(File.ReadAllText(moved), Is.EqualTo("a"));
            Assert.That(File.ReadAllText(deleted), Is.EqualTo("b"));
            Assert.That(File.Exists(destination), Is.False);
        }
    }

    private static async Task<FileOperationGroup?> ExecuteAndFindCanceledGroupAsync(
        IFileOperationService fileOperations,
        FileOperationRequest request,
        CancellationToken cancellationToken
    ) {
        // 與使用者文件的取消範例相同的寫法：以執行前後的群組識別碼找出本次的群組。
        HashSet<Guid> previousIds = [.. fileOperations.GetHistory().Select(item => item.Id)];
        try {
            await fileOperations.ExecuteAsync(request, cancellationToken);
        } catch (OperationCanceledException) {
            return fileOperations.GetHistory().FirstOrDefault(item => !previousIds.Contains(item.Id));
        }

        throw new InvalidOperationException("預期執行會被取消。");
    }

    [Test]
    public async Task ExecuteAsync_OperationCanceledNotFromToken_RecordsExecutedEntriesAndRethrowsAsync() {
        FileOperationService service = CreateService();
        string first = Demo("a.txt", "a");
        string second = Demo("b.txt", "b");
        recycleBin.AfterRecycle = () => {
            if (recycleBin.RecycleCount == 2) {
                throw new OperationCanceledException();
            }
        };
        List<int> historyCountsWhenRaised = [];
        service.HistoryChanged += (_, _) => historyCountsWhenRaised.Add(CreateService().GetHistory().Count);

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await service.ExecuteAsync(Request("刪除", FileOperation.Delete(first), FileOperation.Delete(second)))
        );
        FileOperationGroup persisted = CreateService().GetHistory().Single();
        recycleBin.AfterRecycle = null;
        FileUndoResult undo = await CreateService().UndoGroupAsync(persisted.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.GetHistory(), Has.Count.EqualTo(1));
            Assert.That(persisted.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(persisted.Entries[1].Status, Is.EqualTo(FileOperationEntryStatus.NotStarted));
            Assert.That(historyCountsWhenRaised, Is.EqualTo(new[] { 1 }));
            Assert.That(undo.RestoredCount, Is.EqualTo(1));
            Assert.That(File.Exists(first), Is.True);
        }
    }

    [Test]
    public async Task ExecuteAsync_UnexpectedExceptionBeforeAnyEntryExecuted_CreatesNoGroupAndRaisesNothingAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "a");
        recycleBin.AfterRecycle = () => throw new InvalidOperationException("boom");
        int raised = 0;
        service.HistoryChanged += (_, _) => raised++;

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await service.ExecuteAsync(Request("刪除", FileOperation.Delete(source)))
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.GetHistory(), Is.Empty);
            Assert.That(CreateService().GetHistory(), Is.Empty);
            Assert.That(raised, Is.Zero);
        }
    }

    [Test]
    public async Task ExecuteAsync_UnexpectedExceptionAndJournalWriteFails_ThrowsOriginalExceptionAsync() {
        File.WriteAllText(Path.Combine(dataDirectory, "blocked"), "a file where a folder is needed");
        ListLogger<FileOperationService> logger = new();
        FileOperationService service = new(
            store,
            new FileOperationHistoryOptions { JournalFileName = Path.Combine("blocked", "journal.json") },
            recycleBin,
            timeProvider,
            logger
        );
        string folder = Path.Combine(demoDirectory, "x");
        string source = Demo("a.txt", "a");
        recycleBin.AfterRecycle = () => throw new InvalidOperationException("boom");

        InvalidOperationException? thrown = await Assert.CatchAsync<InvalidOperationException>(
            async () => await service.ExecuteAsync(Request("混合", FileOperation.CreateFolder(folder), FileOperation.Delete(source)))
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(thrown, Is.Not.Null);
            Assert.That(Directory.Exists(folder), Is.True);
            Assert.That(logger.Of(LogLevel.Error).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4934 }));
        }
    }

    [Test]
    public async Task UndoGroupAsync_OperationCanceledNotFromToken_PersistsRestoredEntriesBeforeRaisingAndRethrowsAsync() {
        FileOperationService service = CreateService();
        string deleted = Demo("a.txt", "alpha");
        string source = Demo("b.txt", "beta");
        string copy = Path.Combine(demoDirectory, "copy.txt");
        FileOperationGroup group = await service.ExecuteAsync(Request("混合", FileOperation.Copy(source, copy), FileOperation.Delete(deleted)));
        recycleBin.AfterRecycle = () => throw new OperationCanceledException();
        List<FileOperationEntryStatus> persistedStatusesWhenRaised = [];
        service.HistoryChanged += (_, _) => persistedStatusesWhenRaised.Add(CreateService().GetHistory()[0].Entries[1].Status);

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await service.UndoGroupAsync(group.Id));
        FileOperationGroup persisted = CreateService().GetHistory().Single();

        using (Assert.EnterMultipleScope()) {
            Assert.That(service.GetHistory()[0].Entries[1].Status, Is.EqualTo(FileOperationEntryStatus.Undone));
            Assert.That(persisted.Entries[1].Status, Is.EqualTo(FileOperationEntryStatus.Undone));
            Assert.That(persisted.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(persistedStatusesWhenRaised, Is.EqualTo(new[] { FileOperationEntryStatus.Undone }));
            Assert.That(File.Exists(deleted), Is.True);
        }
    }

    [Test]
    public async Task UndoGroupAsync_UnexpectedExceptionBeforeAnyEntryRestored_RaisesNothingAsync() {
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        string copy = Path.Combine(demoDirectory, "copy.txt");
        FileOperationGroup group = await service.ExecuteAsync(Request("複製", FileOperation.Copy(source, copy)));
        recycleBin.AfterRecycle = () => throw new OperationCanceledException();
        int raised = 0;
        service.HistoryChanged += (_, _) => raised++;

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await service.UndoGroupAsync(group.Id));

        using (Assert.EnterMultipleScope()) {
            Assert.That(raised, Is.Zero);
            Assert.That(CreateService().GetHistory().Single().Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
        }
    }

    [Test]
    public async Task ExecuteAsync_JournalWriteFails_ThrowsIOExceptionButKeepsOperationAsync() {
        string blocked = Path.Combine(dataDirectory, "blocked");
        FileOperationService service = new(
            store,
            new FileOperationHistoryOptions { JournalFileName = Path.Combine("blocked", "journal.json") },
            recycleBin,
            timeProvider
        );
        File.WriteAllText(blocked, "a file where a folder is needed");
        string folder = Path.Combine(demoDirectory, "x");

        await Assert.ThrowsAsync<IOException>(async () => await service.ExecuteAsync(Request("建立", FileOperation.CreateFolder(folder))));

        Assert.That(Directory.Exists(folder), Is.True);
    }

    [Test]
    public async Task UndoGroupAsync_CancelledAfterFirstEntryRestored_PublishesPersistsAndThrowsAsync() {
        FileOperationService service = CreateService();
        string deleted = Demo("a.txt", "alpha");
        string source = Demo("b.txt", "beta");
        string copy = Path.Combine(demoDirectory, "copy.txt");
        FileOperationGroup group = await service.ExecuteAsync(Request("混合", FileOperation.Delete(deleted), FileOperation.Copy(source, copy)));
        using CancellationTokenSource cancellation = new();
        recycleBin.AfterRecycle = cancellation.Cancel;
        List<FileOperationEntryStatus> statusesWhenRaised = [];
        service.HistoryChanged += (_, _) => statusesWhenRaised.Add(service.GetHistory()[0].Entries[1].Status);

        OperationCanceledException? thrown = await Assert.CatchAsync<OperationCanceledException>(
            async () => await service.UndoGroupAsync(group.Id, cancellation.Token)
        );
        FileOperationGroup persisted = CreateService().GetHistory().Single();

        using (Assert.EnterMultipleScope()) {
            Assert.That(thrown, Is.Not.Null);
            Assert.That(service.GetHistory()[0].Entries[1].Status, Is.EqualTo(FileOperationEntryStatus.Undone));
            Assert.That(service.GetHistory()[0].Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(persisted.Entries[1].Status, Is.EqualTo(FileOperationEntryStatus.Undone));
            Assert.That(persisted.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(statusesWhenRaised, Is.EqualTo(new[] { FileOperationEntryStatus.Undone }));
            Assert.That(File.Exists(copy), Is.False);
            Assert.That(File.Exists(deleted), Is.False);
        }
    }

    [Test]
    public async Task UndoGroupAsync_CancelledAfterTokenReissued_PersistsNewTokenSoLaterUndoRestoresAsync() {
        recycleBin.ReissueTokenWhenOccupied = true;
        FileOperationService service = CreateService();
        string source = Demo("a.txt", "alpha");
        string other = Demo("b.txt", "beta");
        string moved = Path.Combine(demoDirectory, "moved.txt");
        FileOperationGroup group = await service.ExecuteAsync(Request("混合", FileOperation.Move(other, moved), FileOperation.Delete(source)));
        File.WriteAllText(source, "occupant");
        using CancellationTokenSource cancellation = new();
        recycleBin.AfterRestore = cancellation.Cancel;

        await Assert.CatchAsync<OperationCanceledException>(async () => await service.UndoGroupAsync(group.Id, cancellation.Token));
        File.Delete(source);
        recycleBin.AfterRestore = null;
        FileOperationService afterRestart = CreateService();
        FileUndoResult second = await afterRestart.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(second.RestoredCount, Is.EqualTo(2));
            Assert.That(second.Skipped, Is.Empty);
            Assert.That(File.ReadAllText(source), Is.EqualTo("alpha"));
            Assert.That(File.ReadAllText(other), Is.EqualTo("beta"));
        }
    }

    [Test]
    public async Task GetHistory_MoveEntryWithoutDestinationPath_SkipsThatGroupAsync() {
        FileOperationService service = CreateService();
        FileOperationGroup kept = await service.ExecuteAsync(Request("保留", FileOperation.CreateFolder(Path.Combine(demoDirectory, "x"))));
        await service.ExecuteAsync(Request("移動", FileOperation.Move(Demo("a.txt", "alpha"), Path.Combine(demoDirectory, "moved.txt"))));
        string path = Path.Combine(dataDirectory, "file-operations.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        foreach (JsonNode? group in root["Groups"]!.AsArray()) {
            foreach (JsonNode? entry in group!["Entries"]!.AsArray()) {
                if (entry!["Kind"]!.GetValue<string>() == "Move") {
                    entry.AsObject().Remove("DestinationPath");
                }
            }
        }

        await store.WriteAsync("file-operations.json", Encoding.UTF8.GetBytes(root.ToJsonString()));

        IReadOnlyList<FileOperationGroup> history = CreateService().GetHistory();

        Assert.That(history.Select(item => item.Id), Is.EqualTo(new[] { kept.Id }));
    }

    [Test]
    public async Task GetHistory_CorruptJournalUnderNonGregorianCulture_NamesCopyWithInvariantTimestampAsync() {
        await store.WriteAsync("file-operations.json", Encoding.UTF8.GetBytes("{ not json"));
        CultureInfo original = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");

            CreateService().GetHistory();
        } finally {
            CultureInfo.CurrentCulture = original;
        }

        Assert.That(
            Directory.GetFiles(dataDirectory, "file-operations.json.corrupt-*").Select(Path.GetFileName),
            Is.EqualTo(new[] { "file-operations.json.corrupt-20260301080000" })
        );
    }

    [Test]
    public void FileOperation_PathWithTrailingSeparator_RemovesTrailingSeparator() {
        string folder = Path.Combine(demoDirectory, "tree");

        FileOperation delete = FileOperation.Delete(folder + Path.DirectorySeparatorChar);
        FileOperation rename = FileOperation.Rename(folder + Path.AltDirectorySeparatorChar, "tree2");
        FileOperation move = FileOperation.Move(folder + Path.DirectorySeparatorChar, folder + "-moved" + Path.DirectorySeparatorChar);

        using (Assert.EnterMultipleScope()) {
            Assert.That(delete.SourcePath, Is.EqualTo(folder));
            Assert.That(rename.SourcePath, Is.EqualTo(folder));
            Assert.That(rename.DestinationPath, Is.EqualTo(Path.Combine(demoDirectory, "tree2")));
            Assert.That(move.SourcePath, Is.EqualTo(folder));
            Assert.That(move.DestinationPath, Is.EqualTo(folder + "-moved"));
        }
    }

    [Test]
    public void FileOperation_RootPath_KeepsRoot() {
        string root = Path.GetPathRoot(demoDirectory)!;

        FileOperation operation = FileOperation.CreateFolder(root);

        Assert.That(operation.SourcePath, Is.EqualTo(root));
    }

    [TestCase(".")]
    [TestCase("..")]
    public void FileOperation_RenameToDotName_Throws(string newName) {
        Assert.Throws<ArgumentException>(() => FileOperation.Rename(Path.Combine(demoDirectory, "a.txt"), newName));
    }

    [Test]
    public async Task ExecuteAsync_RenameFolderGivenWithTrailingSeparator_RenamesAndUndoesAsync() {
        FileOperationService service = CreateService();
        string folder = Path.Combine(demoDirectory, "tree");
        Directory.CreateDirectory(folder);

        FileOperationGroup group = await service.ExecuteAsync(Request("改名", FileOperation.Rename(folder + Path.DirectorySeparatorChar, "tree2")));
        bool renamed = Directory.Exists(Path.Combine(demoDirectory, "tree2"));
        FileUndoResult undo = await service.UndoGroupAsync(group.Id);

        using (Assert.EnterMultipleScope()) {
            Assert.That(group.Entries[0].Status, Is.EqualTo(FileOperationEntryStatus.Done));
            Assert.That(renamed, Is.True);
            Assert.That(undo.RestoredCount, Is.EqualTo(1));
            Assert.That(Directory.Exists(folder), Is.True);
        }
    }

    [Test]
    public void Constructor_InvalidOptions_Throws() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FileOperationService(store, new FileOperationHistoryOptions { MaxGroups = 0 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FileOperationService(store, new FileOperationHistoryOptions { MaxAge = TimeSpan.Zero }));
        }
    }

    [Test]
    public void FileOperation_RelativePath_Throws() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentException>(() => FileOperation.Move("a.txt", Path.Combine(demoDirectory, "b.txt")));
            Assert.Throws<ArgumentException>(() => FileOperation.Rename(Path.Combine(demoDirectory, "a.txt"), "x/y.txt"));
        }
    }

    [Test]
    public async Task AddDesktopKitFileOperations_ResolvesServiceWithRecycleBinAndConfiguredOptionsAsync() {
        ServiceCollection services = new();
        services.AddDesktopKitStorage("DesktopKitTests.App", options => options.RootOverride = dataDirectory);
        services.AddSingleton<IRecycleBin>(recycleBin);
        services.AddDesktopKitFileOperations(options => options.JournalFileName = "ops.json");
        using ServiceProvider provider = services.BuildServiceProvider();

        IFileOperationService service = provider.GetRequiredService<IFileOperationService>();
        await service.ExecuteAsync(Request("建立", FileOperation.CreateFolder(Path.Combine(demoDirectory, "x"))));

        using (Assert.EnterMultipleScope()) {
            Assert.That(provider.GetRequiredService<IFileOperationService>(), Is.SameAs(service));
            Assert.That(File.Exists(Path.Combine(dataDirectory, "ops.json")), Is.True);
        }
    }

    [Test]
    public void AddDesktopKitFileOperations_InvalidOptions_Throws() {
        ServiceCollection services = new();

        Assert.Throws<ArgumentOutOfRangeException>(() => services.AddDesktopKitFileOperations(options => options.MaxGroups = 0));
    }

    private FileOperationService CreateService() {
        return new FileOperationService(store, new FileOperationHistoryOptions(), recycleBin, timeProvider);
    }

    private string Demo(string name, string content) {
        string path = Path.Combine(demoDirectory, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static FileOperationRequest Request(string name, params FileOperation[] operations) {
        return new FileOperationRequest { DisplayName = name, Operations = operations };
    }

    private sealed class CancelingTimeProvider : TimeProvider {
        private readonly CancellationTokenSource cancellation;

        public CancelingTimeProvider(CancellationTokenSource cancellation) {
            this.cancellation = cancellation;
        }

        public bool IsArmed { get; set; }

        public override DateTimeOffset GetUtcNow() {
            if (IsArmed) {
                cancellation.Cancel();
            }

            return base.GetUtcNow();
        }
    }
}
