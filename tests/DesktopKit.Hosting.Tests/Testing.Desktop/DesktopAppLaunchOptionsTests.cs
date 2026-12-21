using CloudyWing.DesktopKit.Testing.Desktop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

[TestFixture]
internal sealed class DesktopAppLaunchOptionsTests {
    [Test]
    public void Validate_DefaultsWithExecutable_DoesNotThrow() {
        DesktopAppLaunchOptions sut = CreateOptions();

        Assert.DoesNotThrow(sut.Validate);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Validate_BlankExecutablePath_ThrowsArgumentException(string path) {
        DesktopAppLaunchOptions sut = CreateOptions(path);

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [TestCase("")]
    [TestCase(" ")]
    public void Validate_BlankTemporaryRootName_ThrowsArgumentException(string name) {
        DesktopAppLaunchOptions sut = CreateOptions();
        sut.TemporaryRootName = name;

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [Test]
    public void Validate_TemporaryRootNameWithInvalidFileNameChar_ThrowsArgumentException() {
        DesktopAppLaunchOptions sut = CreateOptions();
        sut.TemporaryRootName = "a|b";

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [TestCase(".")]
    [TestCase("..")]
    public void Validate_TemporaryRootNameIsDotSegment_ThrowsArgumentException(string name) {
        DesktopAppLaunchOptions sut = CreateOptions();
        sut.TemporaryRootName = name;

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [Test]
    public void Validate_BlankUserDataDirectoryVariable_ThrowsArgumentException() {
        DesktopAppLaunchOptions sut = CreateOptions();
        sut.UserDataDirectoryVariable = " ";

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [Test]
    public void Validate_BlankStartupMarkerVariable_ThrowsArgumentException() {
        DesktopAppLaunchOptions sut = CreateOptions();
        sut.StartupMarkerVariable = " ";

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Validate_NonPositiveStartupTimeout_ThrowsArgumentOutOfRange(int seconds) {
        DesktopAppLaunchOptions sut = CreateOptions();
        sut.StartupTimeout = TimeSpan.FromSeconds(seconds);

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Validate_NonPositiveShutdownTimeout_ThrowsArgumentOutOfRange(int seconds) {
        DesktopAppLaunchOptions sut = CreateOptions();
        sut.ShutdownTimeout = TimeSpan.FromSeconds(seconds);

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Validate_NonPositivePollInterval_ThrowsArgumentOutOfRange(int milliseconds) {
        DesktopAppLaunchOptions sut = CreateOptions();
        sut.PollInterval = TimeSpan.FromMilliseconds(milliseconds);

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [TestCase("startup", 4294967295d)]
    [TestCase("startup", 1e14)]
    [TestCase("shutdown", 4294967295d)]
    [TestCase("shutdown", 1e14)]
    [TestCase("poll", 2147483648d)]
    [TestCase("poll", 4294967295d)]
    [TestCase("poll", 1e14)]
    public void Validate_TimeAboveTimerLimit_ThrowsArgumentOutOfRange(string target, double milliseconds) {
        DesktopAppLaunchOptions sut = CreateOptions();
        TimeSpan value = TimeSpan.FromMilliseconds(milliseconds);
        switch (target) {
            case "startup":
                sut.StartupTimeout = value;
                break;
            case "shutdown":
                sut.ShutdownTimeout = value;
                break;
            default:
                sut.PollInterval = value;
                break;
        }

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [Test]
    public void Validate_TimeAtTimerLimit_DoesNotThrow() {
        DesktopAppLaunchOptions sut = CreateOptions();
        TimeSpan limit = TimeSpan.FromMilliseconds(uint.MaxValue - 1d);
        sut.StartupTimeout = limit;
        sut.ShutdownTimeout = limit;
        sut.PollInterval = TimeSpan.FromMilliseconds(int.MaxValue);

        Assert.DoesNotThrow(sut.Validate);
    }

    private static DesktopAppLaunchOptions CreateOptions(string path = "App.exe") {
        return new DesktopAppLaunchOptions { ExecutablePath = path };
    }
}
