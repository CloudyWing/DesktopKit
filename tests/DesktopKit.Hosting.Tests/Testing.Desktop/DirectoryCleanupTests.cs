using System.IO;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Testing.Desktop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

[TestFixture]
internal sealed class DirectoryCleanupTests {
    private string directory = null!;

    [SetUp]
    public void SetUp() {
        directory = HostTestHelpers.CreateTemporaryDirectory();
    }

    [TearDown]
    public void TearDown() {
        DirectoryCleanup.TryDelete(directory, 3, TimeSpan.FromMilliseconds(20));
    }

    [Test]
    public void TryDelete_Missing_ReturnsTrue() {
        bool result = DirectoryCleanup.TryDelete(Path.Combine(directory, "missing"));

        Assert.That(result, Is.True);
    }

    [Test]
    public void TryDelete_Unlocked_DeletesAndReturnsTrue() {
        File.WriteAllText(Path.Combine(directory, "a.txt"), "a");

        bool result = DirectoryCleanup.TryDelete(directory, 3, TimeSpan.FromMilliseconds(20));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(Directory.Exists(directory), Is.False);
        }
    }

    [Test]
    public void TryDelete_LockedThroughAllAttempts_ReturnsFalse() {
        using FileStream locked = new(Path.Combine(directory, "locked.txt"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        bool result = DirectoryCleanup.TryDelete(directory, 3, TimeSpan.FromMilliseconds(20));

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(Directory.Exists(directory), Is.True);
        }
    }

    [Test]
    public void TryDelete_LockReleasedBeforeLastAttempt_ReturnsTrue() {
        FileStream locked = new(Path.Combine(directory, "locked.txt"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        Task release = Task.Run(async () => {
            await Task.Delay(150);
            await locked.DisposeAsync();
        });

        bool result = DirectoryCleanup.TryDelete(directory, 20, TimeSpan.FromMilliseconds(50));
        release.GetAwaiter().GetResult();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(Directory.Exists(directory), Is.False);
        }
    }
}
