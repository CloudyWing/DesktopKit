using System.IO;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Testing.Desktop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

[TestFixture]
internal sealed class StartupMarkerWaiterTests {
    private string directory = null!;

    [SetUp]
    public void SetUp() {
        directory = HostTestHelpers.CreateTemporaryDirectory();
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(directory, recursive: true);
    }

    [Test]
    public void Wait_MarkerAppears_ReturnsReady() {
        string marker = Path.Combine(directory, "marker.json");
        int polls = 0;

        StartupMarkerWaitResult result = StartupMarkerWaiter.Wait(
            marker,
            () => {
                if (++polls == 3) {
                    File.WriteAllText(marker, "{}");
                }

                return false;
            },
            TimeSpan.FromSeconds(5),
            TimeSpan.FromMilliseconds(10),
            TimeProvider.System
        );

        Assert.That(result, Is.EqualTo(StartupMarkerWaitResult.Ready));
    }

    [Test]
    public void Wait_ProcessExitsFirst_ReturnsExited() {
        StartupMarkerWaitResult result = StartupMarkerWaiter.Wait(
            Path.Combine(directory, "marker.json"),
            () => true,
            TimeSpan.FromSeconds(5),
            TimeSpan.FromMilliseconds(10),
            TimeProvider.System
        );

        Assert.That(result, Is.EqualTo(StartupMarkerWaitResult.Exited));
    }

    [Test]
    public void Wait_MarkerAndExitBoth_ReturnsReady() {
        string marker = Path.Combine(directory, "marker.json");
        File.WriteAllText(marker, "{}");

        StartupMarkerWaitResult result = StartupMarkerWaiter.Wait(marker, () => true, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(10), TimeProvider.System);

        Assert.That(result, Is.EqualTo(StartupMarkerWaitResult.Ready));
    }

    [Test]
    public void Wait_MarkerWrittenBeforeExitCheck_ReturnsReady() {
        string marker = Path.Combine(directory, "marker.json");

        StartupMarkerWaitResult result = StartupMarkerWaiter.Wait(
            marker,
            () => {
                File.WriteAllText(marker, "{}");
                return true;
            },
            TimeSpan.FromSeconds(5),
            TimeSpan.FromMilliseconds(10),
            TimeProvider.System
        );

        Assert.That(result, Is.EqualTo(StartupMarkerWaitResult.Ready));
    }

    [Test]
    public void Wait_NeitherWithinTimeout_ReturnsTimedOut() {
        StartupMarkerWaitResult result = StartupMarkerWaiter.Wait(
            Path.Combine(directory, "marker.json"),
            () => false,
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromMilliseconds(10),
            TimeProvider.System
        );

        Assert.That(result, Is.EqualTo(StartupMarkerWaitResult.TimedOut));
    }
}
