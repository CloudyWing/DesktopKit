using System.IO;
using CloudyWing.DesktopKit.Testing.Desktop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

[TestFixture]
internal sealed class ScreenshotPathsTests {
    private static readonly DateTimeOffset Timestamp = new(2026, 12, 10, 13, 5, 9, 42, TimeSpan.Zero);

    [Test]
    public void Create_InvalidCharacters_ReplacesWithUnderscore() {
        string result = ScreenshotPaths.Create(@"C:\shots", "a/b:c*d", Timestamp);

        Assert.That(Path.GetFileName(result), Is.EqualTo("20261210-130509-042-a_b_c_d.png"));
    }

    [Test]
    public void Create_Always_ReturnsPngUnderDirectoryWithTimestamp() {
        string result = ScreenshotPaths.Create(@"C:\shots", "home", Timestamp);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(@"C:\shots\20261210-130509-042-home.png"));
            Assert.That(Path.GetExtension(result), Is.EqualTo(".png"));
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Create_BlankName_Throws(string name) {
        Assert.Throws<ArgumentException>(() => ScreenshotPaths.Create(@"C:\shots", name, Timestamp));
    }
}
