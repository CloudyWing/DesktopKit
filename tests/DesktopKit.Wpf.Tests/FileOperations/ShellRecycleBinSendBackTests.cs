using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.FileOperations;

[TestFixture]
public sealed class ShellRecycleBinSendBackTests {
    [Test]
    public void ClassifySendBack_SentBackWithToken_KeepsCallerStatusAndToken() {
        ShellFileOperationInterop.ShellDeleteOutcome outcome = new(false, 0, "new-token");

        RecycleRestoreOutcome result = ShellRecycleBin.ClassifySendBack(RecycleRestoreResult.OriginalPathOccupied, outcome);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(RecycleRestoreResult.OriginalPathOccupied));
            Assert.That(result.Token, Is.EqualTo("new-token"));
        }
    }

    [Test]
    public void ClassifySendBack_UserConfirmedPermanentDelete_ReturnsNotFoundWithoutToken() {
        ShellFileOperationInterop.ShellDeleteOutcome outcome = new(false, 0, null);

        RecycleRestoreOutcome result = ShellRecycleBin.ClassifySendBack(RecycleRestoreResult.OriginalPathOccupied, outcome);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(RecycleRestoreResult.NotFound));
            Assert.That(result.Token, Is.Null);
        }
    }

    [TestCase(RecycleRestoreResult.OriginalPathOccupied)]
    [TestCase(RecycleRestoreResult.Failed)]
    public void ClassifySendBack_Aborted_ReturnsFailedWithoutToken(RecycleRestoreResult callerStatus) {
        ShellFileOperationInterop.ShellDeleteOutcome outcome = new(true, 0, null);

        RecycleRestoreOutcome result = ShellRecycleBin.ClassifySendBack(callerStatus, outcome);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(RecycleRestoreResult.Failed));
            Assert.That(result.Token, Is.Null);
        }
    }

    [Test]
    public void ClassifySendBack_NegativeDeleteResult_ReturnsFailedWithoutToken() {
        ShellFileOperationInterop.ShellDeleteOutcome outcome = new(false, unchecked((int)0x80070020), "ignored");

        RecycleRestoreOutcome result = ShellRecycleBin.ClassifySendBack(RecycleRestoreResult.OriginalPathOccupied, outcome);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(RecycleRestoreResult.Failed));
            Assert.That(result.Token, Is.Null);
        }
    }
}
