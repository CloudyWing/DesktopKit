using System.IO;
using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.FileOperations;

/// <summary>
/// 不經過 Shell 的檢查：權杖結構驗證與 Shell 例外的分類。
/// </summary>
[TestFixture]
public sealed class ShellRecycleBinGuardTests {
    [Test]
    public void IsValidItemIdList_TwoSegmentsWithTerminator_ReturnsTrue() {
        byte[] bytes = [0x04, 0x00, 0x01, 0x02, 0x03, 0x00, 0x09, 0x00, 0x00];

        Assert.That(ShellRecycleBin.IsValidItemIdList(bytes), Is.True);
    }

    [Test]
    public void IsValidItemIdList_OnlyTerminator_ReturnsTrue() {
        Assert.That(ShellRecycleBin.IsValidItemIdList([0x00, 0x00]), Is.True);
    }

    [TestCase("AQ==", Description = "單一位元組")]
    [TestCase("//8=", Description = "段落長度 65535 超出緩衝區")]
    [TestCase("BAABAg==", Description = "段落完整但沒有結尾的 0")]
    [TestCase("BAABAgAAAA==", Description = "結尾的 0 之後還有多餘位元組")]
    [TestCase("BAABAgA=", Description = "結尾的 0 只有一個位元組")]
    [TestCase("AQAAAA==", Description = "段落長度小於 2")]
    [TestCase("CAABAgAA", Description = "段落長度 8 超出緩衝區")]
    public void IsValidItemIdList_MalformedBytes_ReturnsFalse(string base64) {
        byte[] bytes = Convert.FromBase64String(base64);

        Assert.That(ShellRecycleBin.IsValidItemIdList(bytes), Is.False);
    }

    [Test]
    public void IsValidItemIdList_Empty_ReturnsFalse() {
        Assert.That(ShellRecycleBin.IsValidItemIdList([]), Is.False);
    }

    [TestCase("AQ==")]
    [TestCase("//8=")]
    [TestCase("BAABAg==")]
    [TestCase("not base64")]
    public async Task RestoreAsync_MalformedToken_ReturnsNotFoundWithoutCallingShellAsync(string token) {
        ShellRecycleBin bin = new();
        string path = Path.Combine(Path.GetTempPath(), $"dk-guard-{Guid.NewGuid():N}.txt");

        RecycleRestoreOutcome outcome = await bin.RestoreAsync(token, path);

        using (Assert.EnterMultipleScope()) {
            Assert.That(outcome.Status, Is.EqualTo(RecycleRestoreResult.NotFound));
            Assert.That(outcome.Token, Is.Null);
            Assert.That(File.Exists(path), Is.False);
        }
    }

    [Test]
    public void ClassifyRestoreException_ItemOrPathMissing_ReturnsNotFound() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(ShellRecycleBin.ClassifyRestoreException(new FileNotFoundException()), Is.EqualTo(RecycleRestoreResult.NotFound));
            Assert.That(ShellRecycleBin.ClassifyRestoreException(new DirectoryNotFoundException()), Is.EqualTo(RecycleRestoreResult.NotFound));
            Assert.That(ShellRecycleBin.ClassifyRestoreException(new COMException("not found", unchecked((int)0x80070002))), Is.EqualTo(RecycleRestoreResult.NotFound));
            Assert.That(ShellRecycleBin.ClassifyRestoreException(new COMException("path not found", unchecked((int)0x80070003))), Is.EqualTo(RecycleRestoreResult.NotFound));
        }
    }

    [Test]
    public void ClassifyRestoreException_OtherFailures_ReturnsFailed() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(ShellRecycleBin.ClassifyRestoreException(new UnauthorizedAccessException()), Is.EqualTo(RecycleRestoreResult.Failed));
            Assert.That(ShellRecycleBin.ClassifyRestoreException(new IOException()), Is.EqualTo(RecycleRestoreResult.Failed));
            Assert.That(ShellRecycleBin.ClassifyRestoreException(new InvalidOperationException()), Is.EqualTo(RecycleRestoreResult.Failed));
            Assert.That(ShellRecycleBin.ClassifyRestoreException(new COMException("access denied", unchecked((int)0x80070005))), Is.EqualTo(RecycleRestoreResult.Failed));
            Assert.That(ShellRecycleBin.ClassifyRestoreException(new COMException("unspecified", unchecked((int)0x80004005))), Is.EqualTo(RecycleRestoreResult.Failed));
        }
    }

    [Test]
    public void IsShellFailure_ClrConvertedHResultExceptions_ReturnsTrue() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(ShellRecycleBin.IsShellFailure(new COMException()), Is.True);
            Assert.That(ShellRecycleBin.IsShellFailure(new FileNotFoundException()), Is.True);
            Assert.That(ShellRecycleBin.IsShellFailure(new DirectoryNotFoundException()), Is.True);
            Assert.That(ShellRecycleBin.IsShellFailure(new UnauthorizedAccessException()), Is.True);
            Assert.That(ShellRecycleBin.IsShellFailure(new IOException()), Is.True);
            Assert.That(ShellRecycleBin.IsShellFailure(new InvalidOperationException()), Is.True);
        }
    }

    [Test]
    public void IsShellFailure_CancellationAndProgrammingErrors_ReturnsFalse() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(ShellRecycleBin.IsShellFailure(new OperationCanceledException()), Is.False);
            Assert.That(ShellRecycleBin.IsShellFailure(new ArgumentNullException()), Is.False);
        }
    }
}
