using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using FlaUI.Core.Definitions;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Testing.Desktop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

[TestFixture]
internal sealed class DesktopAppSessionTests {
    [Test]
    public void Launch_ExecutableMissing_ThrowsFileNotFound() {
        DesktopAppLaunchOptions options = new() {
            ExecutablePath = Path.Combine(Path.GetTempPath(), "DesktopKit.Missing", Guid.NewGuid().ToString("N"), "App.exe")
        };

        Assert.Throws<FileNotFoundException>(() => DesktopAppSession.Launch(options));
    }

    [Test]
    public void Launch_NullOptions_Throws() {
        Assert.Throws<ArgumentNullException>(() => DesktopAppSession.Launch(null!));
    }

    [Test]
    public void Launch_ProcessExitsBeforeMarker_ThrowsWithExitCode() {
        DesktopAppLaunchOptions options = new() {
            ExecutablePath = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = ["/c", "exit", "3"],
            TemporaryRootName = "DesktopKit.SessionTests",
            StartupTimeout = TimeSpan.FromSeconds(30),
            PollInterval = TimeSpan.FromMilliseconds(50)
        };

        InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => DesktopAppSession.Launch(options));

        Assert.That(exception!.Message, Does.Contain("結束碼 3。"));
    }

    [Test]
    public void Launch_ProcessExitsRightAfterMarkerAppears_ThrowsWithExitCode() {
        // cmd 的重新導向目標不加引號，暫存路徑含空白時無法寫入標記。
        Assume.That(Path.GetTempPath(), Does.Not.Contain(" "));
        DesktopAppLaunchOptions options = new() {
            ExecutablePath = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = ["/c", $"echo ready>%{DesktopKitEnvironmentVariables.StartupMarker}% & exit 7"],
            TemporaryRootName = "DesktopKit.SessionTests",
            StartupTimeout = TimeSpan.FromSeconds(30),
            PollInterval = TimeSpan.FromMilliseconds(50)
        };

        InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => DesktopAppSession.Launch(options));

        using (Assert.EnterMultipleScope()) {
            Assert.That(exception!.Message, Does.Contain("標記出現之後隨即結束，結束碼 7。"));
            Assert.That(exception.InnerException, Is.Not.Null);
        }
    }

    [Test]
    public void ExitCode_ProcessExited_ReturnsExitCode() {
        using Process process = StartCmd("exit 5");
        process.WaitForExit();
        DesktopAppSession sut = CreateSessionWithProcess(process);

        Assert.That(sut.ExitCode, Is.EqualTo(5));
    }

    [Test]
    public void ExitCode_ProcessRunning_ReturnsNull() {
        using Process process = StartCmd("ping -n 30 127.0.0.1 > nul");
        try {
            DesktopAppSession sut = CreateSessionWithProcess(process);

            Assert.That(sut.ExitCode, Is.Null);
        } finally {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }
    }

    [Test]
    public void ExitCode_ProcessAlreadyDisposed_ReturnsNull() {
        Process process = StartCmd("exit 5");
        process.WaitForExit();
        DesktopAppSession sut = CreateSessionWithProcess(process);
        process.Dispose();

        Assert.That(sut.ExitCode, Is.Null);
    }

    [Test]
    public void TryGetExitCode_ProcessExited_ReturnsExitCode() {
        using Process process = StartCmd("exit 3");
        process.WaitForExit();

        int? result = DesktopAppSession.TryGetExitCode(process);

        Assert.That(result, Is.EqualTo(3));
    }

    [Test]
    public void TryGetExitCode_ProcessRunning_ReturnsNull() {
        using Process process = StartCmd("ping -n 30 127.0.0.1 > nul");
        try {
            int? result = DesktopAppSession.TryGetExitCode(process);

            Assert.That(result, Is.Null);
        } finally {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }
    }

    [TestCase(60, 10, 50)]
    [TestCase(60, 60, 0)]
    [TestCase(60, 90, 0)]
    public void GetRemainingTimeout_ElapsedWithinOrBeyondTimeout_ReturnsRemainingOrZero(int timeoutSeconds, int elapsedSeconds, int expectedSeconds) {
        TimeSpan result = DesktopAppSession.GetRemainingTimeout(
            TimeSpan.FromSeconds(timeoutSeconds),
            TimeSpan.FromSeconds(elapsedSeconds)
        );

        Assert.That(result, Is.EqualTo(TimeSpan.FromSeconds(expectedSeconds)));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void WaitForElement_NonPositiveTimeout_ThrowsArgumentOutOfRange(int seconds) {
        DesktopAppSession sut = CreateSessionWithoutApplication();

        ArgumentOutOfRangeException? exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => sut.WaitForElement("名稱", ControlType.Button, TimeSpan.FromSeconds(seconds))
        );

        Assert.That(exception!.ParamName, Is.EqualTo("timeout"));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void CloseAndWaitForExit_NonPositiveTimeout_ThrowsArgumentOutOfRange(int seconds) {
        DesktopAppSession sut = CreateSessionWithoutApplication();

        Assert.Throws<ArgumentOutOfRangeException>(() => sut.CloseAndWaitForExit(TimeSpan.FromSeconds(seconds)));
    }

    [TestCase(0)]
    [TestCase(-3)]
    public void GetDialogTexts_MaxDepthLessThanOne_ThrowsArgumentOutOfRange(int maxDepth) {
        DesktopAppSession sut = CreateSessionWithoutApplication();

        Assert.Throws<ArgumentOutOfRangeException>(() => sut.GetDialogTexts("標題", "確定", maxDepth));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" ")]
    public void CaptureWindow_BlankName_ThrowsArgumentException(string? name) {
        DesktopAppSession sut = CreateSessionWithoutApplication();

        Assert.That(() => sut.CaptureWindow(name!), Throws.InstanceOf<ArgumentException>().With.Property("ParamName").EqualTo("name"));
    }

    [Test]
    public void CaptureWindow_ProcessExited_ThrowsInvalidOperationException() {
        using Process process = StartCmd("exit 0");
        process.WaitForExit();
        DesktopAppSession sut = CreateSessionWithProcess(process);

        InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => sut.CaptureWindow("main"));

        Assert.That(exception!.Message, Does.Contain("已結束"));
    }

    [Test]
    public void CaptureWindow_MainWindowHandleNotObtainedAtLaunch_ThrowsInvalidOperationException() {
        using Process process = StartCmd("ping -n 30 127.0.0.1 > nul");
        try {
            DesktopAppSession sut = CreateSessionWithProcess(process);

            InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => sut.CaptureWindow("main"));

            Assert.That(exception!.Message, Does.Contain("啟動時沒有取得主視窗的控制代碼"));
        } finally {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }
    }

    // 參數檢查在存取受測處理序之前就擲出，這些測試不需要真的啟動 App。
    private static DesktopAppSession CreateSessionWithoutApplication() {
        return (DesktopAppSession)RuntimeHelpers.GetUninitializedObject(typeof(DesktopAppSession));
    }

    private static DesktopAppSession CreateSessionWithProcess(Process process) {
        DesktopAppSession session = CreateSessionWithoutApplication();
        FieldInfo field = typeof(DesktopAppSession).GetField("process", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("找不到 DesktopAppSession 的 process 欄位。");
        field.SetValue(session, process);
        return session;
    }

    private static Process StartCmd(string command) {
        ProcessStartInfo startInfo = new(Path.Combine(Environment.SystemDirectory, "cmd.exe")) {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add(command);
        return Process.Start(startInfo) ?? throw new InvalidOperationException("無法啟動 cmd.exe。");
    }
}
