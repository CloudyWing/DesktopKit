using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.FileOperations;

[TestFixture]
public sealed class FileOperationGroupTests {
    [Test]
    public void Counts_OneEntryOfEachStatus_CountsEachCategory() {
        FileOperationGroup sut = CreateGroup(
            FileOperationEntryStatus.Done,
            FileOperationEntryStatus.Undone,
            FileOperationEntryStatus.NotUndoable,
            FileOperationEntryStatus.Failed,
            FileOperationEntryStatus.NotStarted
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.UndoableCount, Is.EqualTo(1));
            Assert.That(sut.SucceededCount, Is.EqualTo(3));
            Assert.That(sut.FailedCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void UndoableCount_NoDoneEntries_IsZero() {
        FileOperationGroup sut = CreateGroup(FileOperationEntryStatus.Undone, FileOperationEntryStatus.NotStarted);

        Assert.That(sut.UndoableCount, Is.Zero);
    }

    [Test]
    public void UndoableCount_NoEntries_IsZero() {
        Assert.That(CreateGroup().UndoableCount, Is.Zero);
    }

    private static FileOperationGroup CreateGroup(params FileOperationEntryStatus[] statuses) {
        return new FileOperationGroup {
            Id = Guid.NewGuid(),
            DisplayName = "群組",
            CreatedAt = DateTimeOffset.UnixEpoch,
            Entries = [
                .. statuses.Select(status => new FileOperationEntry {
                    Id = Guid.NewGuid(),
                    Kind = FileOperationKind.Move,
                    SourcePath = @"C:\a",
                    FailureReason = FileOperationFailureReason.None,
                    Status = status
                })
            ]
        };
    }
}
