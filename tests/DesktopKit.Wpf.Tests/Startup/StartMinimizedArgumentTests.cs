using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class StartMinimizedArgumentTests {
    [Test]
    public void IsRequested_ContainsDefaultArgument_ReturnsTrue() {
        Assert.That(StartMinimized.IsRequested(["--start-minimized"]), Is.True);
    }

    [Test]
    public void IsRequested_CustomArgument_ReturnsTrueOnlyForThatArgument() {
        StartMinimizedOptions options = new() { Argument = "--tray" };

        using (Assert.EnterMultipleScope()) {
            Assert.That(StartMinimized.IsRequested(["--tray"], options), Is.True);
            Assert.That(StartMinimized.IsRequested(["--start-minimized"], options), Is.False);
        }
    }

    [Test]
    public void IsRequested_ArgumentAmongOthers_ReturnsTrue() {
        Assert.That(StartMinimized.IsRequested(["C:\\a.txt", "--start-minimized", "--x"]), Is.True);
    }

    [Test]
    public void Options_Default_ArgumentIsStartMinimized() {
        Assert.That(new StartMinimizedOptions().Argument, Is.EqualTo("--start-minimized"));
    }

    [TestCase(null)]
    [TestCase("--START-MINIMIZED")]
    [TestCase("--start-minimized=1")]
    [TestCase("start-minimized")]
    public void IsRequested_NoMatch_ReturnsFalse(string? argument) {
        string[] arguments = argument is null ? [] : [argument];

        Assert.That(StartMinimized.IsRequested(arguments), Is.False);
    }

    [Test]
    public void IsRequested_NullArguments_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => StartMinimized.IsRequested(null!));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void IsRequested_BlankArgumentOption_ThrowsArgumentException(string argument) {
        StartMinimizedOptions options = new() { Argument = argument };

        Assert.Throws<ArgumentException>(() => StartMinimized.IsRequested(["--x"], options));
    }
}
