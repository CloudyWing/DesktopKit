using System.Diagnostics;
using System.IO;
using System.Text;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Testing.Desktop;
using FlaUI.Core.Definitions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

// 以批次檔代替受測 App：第一個執行個體（帶參數）把預先寫好的訊號複製到訊號檔路徑後持續執行，沒有任何視窗；
// 第二個執行個體（不帶參數）持續執行並占用一個檔案，檔案可刪除即表示它已結束。
[TestFixture]
internal sealed class DesktopAppSessionMinimizedTests {
    private string directory = null!;

    private string temporaryRootName = null!;

    [SetUp]
    public void SetUp() {
        // 目錄名稱固定含空格，涵蓋路徑含空格的情況。
        directory = Path.Combine(HostTestHelpers.CreateTemporaryDirectory(), "fake app");
        Directory.CreateDirectory(directory);
        temporaryRootName = "DesktopKit.MinimizedTests." + Guid.NewGuid().ToString("N");
    }

    [TearDown]
    public void TearDown() {
        // 剛結束的處理序可能仍占用工作目錄，清理以重試處理，不影響測試結果。
        _ = DirectoryCleanup.TryDelete(Path.GetDirectoryName(directory)!);
        string temporaryRoot = Path.Combine(Path.GetTempPath(), temporaryRootName);
        _ = DirectoryCleanup.TryDelete(temporaryRoot);
    }

    [Test]
    public void LaunchMinimized_NullOptions_Throws() {
        Assert.Throws<ArgumentNullException>(() => DesktopAppSession.LaunchMinimized(null!));
    }

    [Test]
    public void LaunchMinimized_ProcessExitsBeforeSignal_ThrowsWithExitCode() {
        DesktopAppLaunchOptions options = CreateOptions("exit 3", TimeSpan.FromSeconds(30));

        InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => DesktopAppSession.LaunchMinimized(options));

        Assert.That(exception!.Message, Does.Contain("結束碼 3。"));
    }

    [Test]
    public void LaunchMinimized_NoSignal_ThrowsTimeoutMentioningHostingVersion() {
        DesktopAppLaunchOptions options = CreateOptions("ping -n 30 127.0.0.1 > nul", TimeSpan.FromSeconds(2));

        TimeoutException? exception = Assert.Throws<TimeoutException>(() => DesktopAppSession.LaunchMinimized(options));

        Assert.That(exception!.Message, Does.Contain("0.3.0").And.Contain("DesktopKit.Hosting"));
    }

    [Test]
    public void LaunchMinimized_AppShowsWindow_ThrowsAndRemovesWorkingDirectory() {
        DesktopAppLaunchOptions options = CreateSignalOptions("shown");
        string root = Path.Combine(Path.GetTempPath(), options.TemporaryRootName);

        InvalidOperationException? exception = Assert.Throws<InvalidOperationException>(() => DesktopAppSession.LaunchMinimized(options));

        using (Assert.EnterMultipleScope()) {
            Assert.That(exception!.Message, Does.Contain("沒有以最小化啟動"));
            Assert.That(Directory.GetDirectories(root), Is.Empty);
        }
    }

    [Test]
    public void HiddenSession_MembersNeedingWindow_ThrowWithoutWaiting() {
        using DesktopAppSession sut = DesktopAppSession.LaunchMinimized(CreateSignalOptions("hidden"));
        Stopwatch stopwatch = Stopwatch.StartNew();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.MainWindowState, Is.EqualTo(DesktopWindowState.Hidden));
            Assert.That(() => sut.MainWindow, Throws.InvalidOperationException.With.Message.Contains("RestoreMainWindow"));
            Assert.That(() => sut.WaitForElement("名稱", ControlType.Button), Throws.InvalidOperationException);
            Assert.That(() => sut.GetDialogTexts("標題"), Throws.InvalidOperationException);
            Assert.That(() => sut.CaptureWindow("main"), Throws.InvalidOperationException.With.Message.Contains("隱藏"));
            Assert.That(sut.CloseAndWaitForExit(), Is.False);
            Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
        }
    }

    [Test]
    public void HiddenSession_Dispose_EndsProcessWithoutShutdownTimeout() {
        DesktopAppSession sut = DesktopAppSession.LaunchMinimized(CreateSignalOptions("hidden"));
        using Process process = Process.GetProcessById(sut.ProcessId);
        Stopwatch stopwatch = Stopwatch.StartNew();

        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(20)));
            Assert.That(process.WaitForExit(5000), Is.True);
            Assert.That(Directory.Exists(sut.WorkingRoot), Is.False);
            Assert.That(() => sut.MainWindow, Throws.InvalidOperationException);
            Assert.That(() => sut.MainWindowState, Throws.InvalidOperationException);
            Assert.That(() => sut.RestoreMainWindow(), Throws.InvalidOperationException);
        }
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void RestoreMainWindow_NonPositiveTimeout_ThrowsArgumentOutOfRange(int seconds) {
        using DesktopAppSession sut = DesktopAppSession.LaunchMinimized(CreateSignalOptions("hidden"));

        Assert.That(
            () => sut.RestoreMainWindow(TimeSpan.FromSeconds(seconds)),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("timeout")
        );
    }

    [Test]
    public void RestoreMainWindow_WindowNeverAppears_ThrowsTimeoutExceptionAndEndsSecondProcess() {
        using DesktopAppSession sut = DesktopAppSession.LaunchMinimized(CreateSignalOptions("hidden"));
        string secondProcessFile = Path.Combine(directory, "second.lock");

        Assert.Throws<TimeoutException>(() => sut.RestoreMainWindow(TimeSpan.FromSeconds(3)));

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.Exists(secondProcessFile), Is.True, "第二個執行個體沒有啟動。");
            Assert.That(() => File.Delete(secondProcessFile), Throws.Nothing.After(5000, 100));
            Assert.That(sut.HasExited, Is.False);
        }
    }

    [TestCase("""{"processId":7}""", true)]
    [TestCase("""{"processId":8}""", false)]
    [TestCase("""{"processId":"8"}""", true)]
    [TestCase("""{"processId":null}""", true)]
    [TestCase("""{"other":1}""", true)]
    [TestCase("[1]", true)]
    [TestCase("ready", true)]
    public void IsMarkerOwnedBy_Content_UsesProcessIdOnlyWhenNumeric(string content, bool expected) {
        bool result = DesktopAppSession.IsMarkerOwnedBy(Encoding.UTF8.GetBytes(content), 7);

        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("")]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHa""")]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden"}""")]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHandle":"5"}""")]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHandle":1e40}""")]
    [TestCase("""{"schema":1,"state":"hidden","windowHandle":5}""")]
    [TestCase("[1]")]
    public void TryReadSignal_IncompleteContent_ReturnsNull(string content) {
        string path = Path.Combine(directory, "incomplete.presented");
        File.WriteAllText(path, content);

        PresentationSignal? result = DesktopAppSession.TryReadSignal(path);

        Assert.That(result, Is.Null);
    }

    [Test]
    public void TryReadSignal_FileMissing_ReturnsNull() {
        PresentationSignal? result = DesktopAppSession.TryReadSignal(Path.Combine(directory, "missing.presented"));

        Assert.That(result, Is.Null);
    }

    // 批次檔沒有視窗，成功還原的路徑改以 PowerShell 建立真實的 WPF 視窗。
    // 只涵蓋最小化到工作列：隱藏視窗要由不帶參數的第二個執行個體喚起，PowerShell 做不到。
    [Test]
    public void RestoreMainWindow_MinimizedWpfWindow_RestoresThenBecomesUnavailableAfterDispose() {
        using DesktopAppSession sut = DesktopAppSession.LaunchMinimized(CreateWindowOptions());
        DesktopWindowState initial = sut.MainWindowState;

        sut.RestoreMainWindow(TimeSpan.FromSeconds(20));

        using (Assert.EnterMultipleScope()) {
            Assert.That(initial, Is.EqualTo(DesktopWindowState.Minimized));
            Assert.That(sut.MainWindowState, Is.EqualTo(DesktopWindowState.Visible));
            Assert.That(sut.MainWindow.Title, Is.EqualTo("minimized fake app"));
        }

        sut.Dispose();

        Assert.That(() => sut.MainWindow, Throws.InvalidOperationException);
    }

    // 控制代碼在啟動後才建立、測試端初讀時已重寫完成，視窗當時又已隱藏。
    [Test]
    public void MainWindow_FirstSignalRewrittenThenHidden_IsAvailable() {
        using DesktopAppSession sut = DesktopAppSession.LaunchMinimized(CreateHiddenWindowOptions(isHandleCreatedAfterPresentation: true));

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.MainWindowState, Is.EqualTo(DesktopWindowState.Hidden));
            Assert.That(() => sut.MainWindow, Throws.Nothing);
        }
    }

    [Test]
    public void MainWindow_HiddenWindowWithHandleAtStartup_ThrowsNeverShown() {
        using DesktopAppSession sut = DesktopAppSession.LaunchMinimized(CreateHiddenWindowOptions(isHandleCreatedAfterPresentation: false));

        Assert.That(() => sut.MainWindow, Throws.InvalidOperationException.With.Message.Contains("尚未顯示過"));
    }

    // 初讀時控制代碼還沒建立，啟動後 App 才重寫訊號，視窗在兩次讀取之間顯示過又隱藏。
    [Test]
    public void MainWindow_SignalRewrittenAfterLaunchThenHidden_BecomesAvailable() {
        DesktopAppLaunchOptions options = CreateScriptOptions(
            """
            $created = [System.Windows.Interop.WindowInteropHelper]::new($window).EnsureHandle()
            Set-Content -LiteralPath "$PSScriptRoot\handle.txt" -Value $created
            $handle = 0
            """,
            "hidden",
            isHandleCreatedAfterPresentation: false
        );
        using DesktopAppSession sut = DesktopAppSession.LaunchMinimized(options);
        Assert.That(() => sut.MainWindow, Throws.InvalidOperationException.With.Message.Contains("尚未顯示過"));

        string handle = File.ReadAllText(Path.Combine(directory, "handle.txt")).Trim();
        File.WriteAllText(
            sut.MarkerPath + PresentationSignal.PathSuffix,
            $$"""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHandle":{{handle}},"handleCreatedAfterPresentation":true}"""
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.MainWindowState, Is.EqualTo(DesktopWindowState.Hidden));
            Assert.That(() => sut.MainWindow, Throws.Nothing);
        }
    }

    private DesktopAppLaunchOptions CreateHiddenWindowOptions(bool isHandleCreatedAfterPresentation) {
        return CreateScriptOptions(
            $$"""
            $handle = [System.Windows.Interop.WindowInteropHelper]::new($window).EnsureHandle()
            """,
            "hidden",
            isHandleCreatedAfterPresentation
        );
    }

    private DesktopAppLaunchOptions CreateWindowOptions() {
        return CreateScriptOptions(
            """
            $window.WindowState = 'Minimized'
            $window.Show()
            $handle = [System.Windows.Interop.WindowInteropHelper]::new($window).Handle
            """,
            "minimized",
            isHandleCreatedAfterPresentation: false
        );
    }

    private DesktopAppLaunchOptions CreateScriptOptions(string prepareWindow, string state, bool isHandleCreatedAfterPresentation) {
        string? pwsh = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => Path.Combine(entry, "pwsh.exe"))
            .FirstOrDefault(File.Exists);
        Assume.That(pwsh, Is.Not.Null, "需要 PowerShell 7。");

        string script = Path.Combine(directory, "window.ps1");
        File.WriteAllText(
            script,
            $$"""
            Add-Type -AssemblyName PresentationFramework
            $window = [System.Windows.Window]@{ Title = 'minimized fake app'; Width = 300; Height = 200; ShowActivated = $false }
            {{prepareWindow}}
            $marker = $env:{{DesktopKitEnvironmentVariables.StartupMarker}}
            Set-Content -LiteralPath $marker -Value "{`"processId`":$PID}"
            Set-Content -LiteralPath "$marker.tmp" -Value "{`"schema`":`"desktopkit.presentation.v1`",`"state`":`"{{state}}`",`"windowHandle`":$handle,`"handleCreatedAfterPresentation`":{{(isHandleCreatedAfterPresentation ? "true" : "false")}}}"
            Move-Item -LiteralPath "$marker.tmp" -Destination "$marker.presented"
            $window.add_Closed({ $window.Dispatcher.InvokeShutdown() })
            [System.Windows.Threading.Dispatcher]::Run()
            """
        );
        return new DesktopAppLaunchOptions {
            ExecutablePath = pwsh!,
            Arguments = ["-NoProfile", "-NonInteractive", "-STA", "-File", script],
            TemporaryRootName = temporaryRootName,
            StartupTimeout = TimeSpan.FromSeconds(30),
            PollInterval = TimeSpan.FromMilliseconds(50)
        };
    }

    private DesktopAppLaunchOptions CreateSignalOptions(string state) {
        File.WriteAllText(
            Path.Combine(directory, "signal.json"),
            $$"""{"schema":"desktopkit.presentation.v1","state":"{{state}}","windowHandle":0}"""
        );

        // 先複製到暫存名稱再改名，訊號檔不會在寫到一半時被讀取。
        string target = $"%{DesktopKitEnvironmentVariables.StartupMarker}%.presented";
        return CreateOptions(
            $"""
            copy /y "%~dp0signal.json" "{target}.tmp" > nul
            move /y "{target}.tmp" "{target}" > nul
            ping -n 60 127.0.0.1 > nul
            """,
            TimeSpan.FromSeconds(30)
        );
    }

    // 批次檔內容只用 ASCII，路徑由 %~dp0 與環境變數取得，不受主控台字碼頁影響。
    private DesktopAppLaunchOptions CreateOptions(string firstInstanceCommands, TimeSpan startupTimeout) {
        string script = Path.Combine(directory, "app.cmd");
        File.WriteAllText(
            script,
            $"""
            @echo off
            if "%~1"=="" goto second
            {firstInstanceCommands}
            exit /b %errorlevel%
            :second
            ping -n 60 127.0.0.1 > "%~dp0second.lock"
            """.ReplaceLineEndings("\r\n")
        );
        return new DesktopAppLaunchOptions {
            ExecutablePath = script,
            Arguments = ["first"],
            TemporaryRootName = temporaryRootName,
            StartupTimeout = startupTimeout,
            PollInterval = TimeSpan.FromMilliseconds(50)
        };
    }
}
