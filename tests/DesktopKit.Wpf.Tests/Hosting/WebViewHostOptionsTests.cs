using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
public sealed class WebViewHostOptionsTests {
    [Test]
    public void Constructor_Default_HasExpectedValues() {
        WebViewHostOptions sut = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.ExternalLinks, Is.EqualTo(ExternalLinkMode.OpenInDefaultBrowser));
            Assert.That(sut.HostPage, Is.EqualTo("wwwroot/index.html"));
            Assert.That(sut.RootSelector, Is.EqualTo("#app"));
            Assert.That(sut.UserDataFolder, Is.Null);
            Assert.That(sut.RootComponentType, Is.Null);
            Assert.That(sut.Recovery, Is.Not.Null);
            Assert.That(sut.IsFrameRecoveryEnabled, Is.True);
        }
    }

    [Test]
    public void Validate_CompleteOptions_DoesNotThrow() {
        WebViewHostOptions sut = CreateValid();

        Assert.DoesNotThrow(sut.Validate);
    }

    [Test]
    public void Validate_UserDataFolderSet_DoesNotThrow() {
        WebViewHostOptions sut = CreateValid();
        sut.UserDataFolder = Path.Combine(Path.GetTempPath(), "wv2");

        Assert.DoesNotThrow(sut.Validate);
    }

    [TestCase("")]
    [TestCase("  ")]
    public void Validate_BlankHostPage_ThrowsArgumentException(string hostPage) {
        WebViewHostOptions sut = CreateValid();
        sut.HostPage = hostPage;

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [Test]
    public void Validate_NullRootComponentType_ThrowsInvalidOperationException() {
        WebViewHostOptions sut = CreateValid();
        sut.RootComponentType = null;

        Assert.Throws<InvalidOperationException>(sut.Validate);
    }

    [Test]
    public void Validate_RootComponentTypeIsNotComponent_ThrowsArgumentException() {
        WebViewHostOptions sut = CreateValid();
        sut.RootComponentType = typeof(string);

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [TestCase("")]
    [TestCase(" ")]
    public void Validate_BlankRootSelector_ThrowsArgumentException(string selector) {
        WebViewHostOptions sut = CreateValid();
        sut.RootSelector = selector;

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("a\0b")]
    public void Validate_InvalidUserDataFolder_ThrowsArgumentException(string folder) {
        WebViewHostOptions sut = CreateValid();
        sut.UserDataFolder = folder;

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [Test]
    public void Validate_ZeroDebounceDelay_ThrowsArgumentOutOfRangeException() {
        WebViewHostOptions sut = CreateValid();
        sut.Recovery.DebounceDelay = TimeSpan.Zero;

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [Test]
    public void Validate_ZeroBusyRecheckDelay_ThrowsArgumentOutOfRangeException() {
        WebViewHostOptions sut = CreateValid();
        sut.Recovery.BusyRecheckDelay = TimeSpan.Zero;

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [Test]
    public void Validate_NegativeReleaseTimeout_ThrowsArgumentOutOfRangeException() {
        WebViewHostOptions sut = CreateValid();
        sut.Recovery.ReleaseTimeout = TimeSpan.FromSeconds(-1);

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [TestCase("debounce", 4294967295d)]
    [TestCase("debounce", 1e14)]
    [TestCase("busyRecheck", 4294967295d)]
    [TestCase("busyRecheck", 1e14)]
    [TestCase("release", 4294967295d)]
    [TestCase("release", 1e14)]
    public void Validate_RecoveryTimeAboveTimerLimit_ThrowsArgumentOutOfRangeException(string target, double milliseconds) {
        WebViewHostOptions sut = CreateValid();
        TimeSpan value = TimeSpan.FromMilliseconds(milliseconds);
        switch (target) {
            case "debounce":
                sut.Recovery.DebounceDelay = value;
                break;
            case "busyRecheck":
                sut.Recovery.BusyRecheckDelay = value;
                break;
            default:
                sut.Recovery.ReleaseTimeout = value;
                break;
        }

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [Test]
    public void Validate_RecoveryTimeAtTimerLimit_DoesNotThrow() {
        WebViewHostOptions sut = CreateValid();
        TimeSpan limit = TimeSpan.FromMilliseconds(uint.MaxValue - 1d);
        sut.Recovery.DebounceDelay = limit;
        sut.Recovery.BusyRecheckDelay = limit;
        sut.Recovery.ReleaseTimeout = limit;

        Assert.DoesNotThrow(sut.Validate);
    }

    private static WebViewHostOptions CreateValid() {
        return new WebViewHostOptions {
            RootComponentType = typeof(SampleRootComponent)
        };
    }

    private sealed class SampleRootComponent : Microsoft.AspNetCore.Components.ComponentBase {
    }
}
