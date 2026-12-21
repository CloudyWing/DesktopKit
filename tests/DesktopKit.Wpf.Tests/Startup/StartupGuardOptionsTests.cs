using System.Windows;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class StartupGuardOptionsTests {
    [Test]
    public void Constructor_Default_HasExpectedValues() {
        StartupGuardOptions sut = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.FailureTitle, Is.EqualTo("無法啟動"));
            Assert.That(sut.FailureMessage, Is.EqualTo("應用程式啟動失敗，請稍後再試一次。"));
            Assert.That(sut.TimedOutMessage, Is.EqualTo("應用程式啟動逾時，請稍後再試一次。"));
            Assert.That(sut.ExitCode, Is.EqualTo(1));
            Assert.That(sut.Timeout, Is.Null);
        }
    }

    [Test]
    public void Validate_DefaultOptions_DoesNotThrow() {
        Assert.DoesNotThrow(new StartupGuardOptions().Validate);
    }

    [TestCase("title")]
    [TestCase("failure")]
    [TestCase("timedout")]
    public void Validate_BlankTitleOrMessages_ThrowsArgumentException(string target) {
        StartupGuardOptions sut = new();
        switch (target) {
            case "title":
                sut.FailureTitle = " ";
                break;
            case "failure":
                sut.FailureMessage = "";
                break;
            default:
                sut.TimedOutMessage = "   ";
                break;
        }

        Assert.Throws<ArgumentException>(sut.Validate);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Validate_NonPositiveTimeout_ThrowsArgumentOutOfRangeException(int seconds) {
        StartupGuardOptions sut = new() { Timeout = TimeSpan.FromSeconds(seconds) };

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [TestCase(4294967295d)]
    [TestCase(1e14)]
    public void Validate_TimeoutAboveTimerLimit_ThrowsArgumentOutOfRangeException(double milliseconds) {
        StartupGuardOptions sut = new() { Timeout = TimeSpan.FromMilliseconds(milliseconds) };

        Assert.Throws<ArgumentOutOfRangeException>(sut.Validate);
    }

    [Test]
    public void Validate_TimeoutAtTimerLimit_DoesNotThrow() {
        StartupGuardOptions sut = new() { Timeout = TimeSpan.FromMilliseconds(uint.MaxValue - 1d) };

        Assert.DoesNotThrow(sut.Validate);
    }

    [Test]
    public void RunAsync_TimeoutMaxValue_ThrowsArgumentOutOfRangeExceptionSynchronouslyAndDoesNotCallStartup() {
        Application application = GetApplication();
        int startupCalls = 0;
        StartupGuardOptions invalid = new() { Timeout = TimeSpan.MaxValue };

        Assert.Throws<ArgumentOutOfRangeException>(() => StartupGuard.RunAsync(
            application,
            _ => {
                startupCalls++;
                return Task.CompletedTask;
            },
            invalid
        ));

        Assert.That(startupCalls, Is.EqualTo(0));
    }

    [Test]
    public void Run_NullApplication_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => StartupGuard.Run(null!, () => { }));
    }

    [Test]
    public void RunAsync_NullStartup_ThrowsArgumentNullExceptionSynchronously() {
        Assert.Throws<ArgumentNullException>(() => StartupGuard.RunAsync(null!, null!));
    }

    [Test]
    public void RunAsync_NullApplication_ThrowsArgumentNullExceptionSynchronously() {
        Assert.Throws<ArgumentNullException>(() => StartupGuard.RunAsync(null!, _ => Task.CompletedTask));
    }

    [TestCase("title")]
    [TestCase("failure")]
    [TestCase("timedout")]
    public void Run_InvalidOptions_ThrowsArgumentExceptionAndDoesNotCallStartup(string target) {
        Application application = GetApplication();
        int startupCalls = 0;
        StartupGuardOptions invalid = CreateInvalidOptions(target);

        Assert.Throws<ArgumentException>(() => StartupGuard.Run(application, () => startupCalls++, invalid));

        Assert.That(startupCalls, Is.EqualTo(0));
    }

    [TestCase("title")]
    [TestCase("failure")]
    [TestCase("timedout")]
    public void RunAsync_InvalidOptions_ThrowsArgumentExceptionSynchronouslyAndDoesNotCallStartup(string target) {
        Application application = GetApplication();
        int startupCalls = 0;
        StartupGuardOptions invalid = CreateInvalidOptions(target);

        Assert.Throws<ArgumentException>(() => StartupGuard.RunAsync(
            application,
            _ => {
                startupCalls++;
                return Task.CompletedTask;
            },
            invalid
        ));

        Assert.That(startupCalls, Is.EqualTo(0));
    }

    [Test]
    public void Run_NonPositiveTimeout_ThrowsArgumentOutOfRangeExceptionAndDoesNotCallStartup() {
        Application application = GetApplication();
        int startupCalls = 0;
        StartupGuardOptions invalid = new() { Timeout = TimeSpan.Zero };

        Assert.Throws<ArgumentOutOfRangeException>(() => StartupGuard.Run(application, () => startupCalls++, invalid));

        Assert.That(startupCalls, Is.EqualTo(0));
    }

    [Test]
    public void RunAsync_NonPositiveTimeout_ThrowsArgumentOutOfRangeExceptionSynchronouslyAndDoesNotCallStartup() {
        Application application = GetApplication();
        int startupCalls = 0;
        StartupGuardOptions invalid = new() { Timeout = TimeSpan.FromSeconds(-1) };

        Assert.Throws<ArgumentOutOfRangeException>(() => StartupGuard.RunAsync(
            application,
            _ => {
                startupCalls++;
                return Task.CompletedTask;
            },
            invalid
        ));

        Assert.That(startupCalls, Is.EqualTo(0));
    }

    private static Application GetApplication() {
        // 選項驗證在呼叫啟動委派之前擲出，Application 只用來通過參數檢查，不會被操作。
        return Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
    }

    private static StartupGuardOptions CreateInvalidOptions(string target) {
        StartupGuardOptions options = new();
        switch (target) {
            case "title":
                options.FailureTitle = " ";
                break;
            case "failure":
                options.FailureMessage = "";
                break;
            default:
                options.TimedOutMessage = "   ";
                break;
        }

        return options;
    }
}
