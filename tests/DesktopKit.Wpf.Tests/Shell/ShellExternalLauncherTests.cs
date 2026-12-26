using System.ComponentModel;
using System.IO;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Shell;

[TestFixture]
public sealed class ShellExternalLauncherTests {
    private FakeStarter starter = null!;
    private ListLogger<ShellExternalLauncher> logger = null!;
    private ShellExternalLauncher sut = null!;

    [SetUp]
    public void SetUp() {
        starter = new FakeStarter();
        logger = new ListLogger<ShellExternalLauncher>();
        sut = new ShellExternalLauncher(starter, path => path == @"C:\data", null, logger);
    }

    [Test]
    public async Task OpenUrlAsync_ValidHttps_StartsWithAbsoluteUriAndReturnsStartedAsync() {
        ExternalLaunchStatus result = await sut.OpenUrlAsync("HTTPS://Example.com/a b");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Started));
            Assert.That(starter.Targets.Single(), Is.EqualTo(new Uri("HTTPS://Example.com/a b").AbsoluteUri));
            Assert.That(starter.Targets.Single(), Is.Not.EqualTo("HTTPS://Example.com/a b"));
        }
    }

    [Test]
    public async Task OpenFolderAsync_ExistingDirectory_StartsWithFullPathAndReturnsStartedAsync() {
        ExternalLaunchStatus result = await sut.OpenFolderAsync(@"C:\data");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Started));
            Assert.That(starter.Targets.Single(), Is.EqualTo(@"C:\data"));
        }
    }

    [Test]
    public async Task OpenUrlAsync_StarterReturnsWithoutException_IsStartedAsync() {
        ExternalLaunchStatus result = await sut.OpenUrlAsync("https://example.com");

        Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Started));
    }

    [Test]
    public async Task OpenUrlAsync_Rejected_DoesNotCallStarterAsync() {
        ExternalLaunchStatus result = await sut.OpenUrlAsync("https://user:pass@example.com");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Rejected));
            Assert.That(starter.Targets, Is.Empty);
        }
    }

    [Test]
    public async Task OpenFolderAsync_NotFound_DoesNotCallStarterAsync() {
        ExternalLaunchStatus result = await sut.OpenFolderAsync(@"C:\missing");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.NotFound));
            Assert.That(starter.Targets, Is.Empty);
        }
    }

    [TestCaseSource(nameof(StartFailures))]
    public async Task OpenUrlAsync_StarterThrows_ReturnsFailedAndLogsWithoutUrlAsync(Exception failure) {
        starter.Failure = failure;

        ExternalLaunchStatus result = await sut.OpenUrlAsync("https://secret.example.com/token");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Failed));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4813), Is.EqualTo(1));
            Assert.That(logger.Entries.Any(entry => entry.Message.Contains("secret.example.com", StringComparison.Ordinal)), Is.False);
        }
    }

    [Test]
    public async Task OpenUrlAsync_StartFails_LogHasErrorCodeWithoutTargetAsync() {
        starter.Failure = new Win32Exception(2, "An error occurred trying to start process 'https://secret.example.com/token'.");

        await sut.OpenUrlAsync("https://secret.example.com/token");

        ListLogger<ShellExternalLauncher>.LogEntry entry = logger.Of(LogLevel.Warning).Single(item => item.EventId.Id == 4813);
        using (Assert.EnterMultipleScope()) {
            Assert.That(entry.Exception, Is.Null);
            Assert.That(entry.Message, Does.Contain(nameof(Win32Exception)).And.Contain("2"));
            Assert.That(entry.Message, Does.Not.Contain("secret.example.com"));
        }
    }

    [Test]
    public async Task OpenFolderAsync_Rejected_LogDoesNotContainPathAsync() {
        ExternalLaunchStatus result = await sut.OpenFolderAsync(@"relative\secret-dir");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Rejected));
            Assert.That(logger.Entries, Is.Not.Empty);
            Assert.That(logger.Entries.Any(entry => entry.Message.Contains("secret-dir", StringComparison.Ordinal)), Is.False);
        }
    }

    [Test]
    public void OpenUrlAsync_NullUrl_ThrowsArgumentNullExceptionSynchronously() {
        Assert.Throws<ArgumentNullException>(() => sut.OpenUrlAsync(null!));
    }

    [Test]
    public void OpenFolderAsync_NullPath_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => sut.OpenFolderAsync(null!));
    }

    [Test]
    public async Task OpenUrlAsync_CancelledToken_ThrowsOperationCanceledExceptionAsync() {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await sut.OpenUrlAsync("https://example.com", cancellation.Token));
        Assert.That(starter.Targets, Is.Empty);
    }

    [Test]
    public async Task OpenUrlAsync_CancelledToken_ReturnsCanceledTaskInsteadOfThrowingSynchronouslyAsync() {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        Task<ExternalLaunchStatus> task = sut.OpenUrlAsync("https://example.com", cancellation.Token);

        await Assert.CatchAsync<OperationCanceledException>(async () => await task);
        Assert.That(starter.Targets, Is.Empty);
    }

    [Test]
    public async Task OpenFolderAsync_CancelledToken_ReturnsCanceledTaskInsteadOfThrowingSynchronouslyAsync() {
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        Task<ExternalLaunchStatus> task = sut.OpenFolderAsync(@"C:\data", cancellation.Token);

        await Assert.CatchAsync<OperationCanceledException>(async () => await task);
        Assert.That(starter.Targets, Is.Empty);
    }

    [Test]
    public async Task OpenFileAsync_DefaultOptions_RejectsEveryFileAsync() {
        ShellExternalLauncher target = CreateFileSut(new FakeSelector(), []);

        ExternalLaunchStatus result = await target.OpenFileAsync(@"C:\data\a.txt");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Rejected));
            Assert.That(starter.Targets, Is.Empty);
        }
    }

    [TestCase(@"C:\data\報 表 一.TXT", @"C:\data\報 表 一.TXT")]
    [TestCase(@"C:\data\sub\..\note three.txt", @"C:\data\note three.txt")]
    public async Task OpenFileAsync_AllowedExistingFile_StartsNormalizedPathAsync(string path, string expected) {
        ShellExternalLauncher target = CreateFileSut(new FakeSelector(), [".txt"]);

        ExternalLaunchStatus result = await target.OpenFileAsync(path);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Started));
            Assert.That(starter.Targets, Is.EqualTo(new[] { expected }));
        }
    }

    [TestCase(@"C:\data\invalid.zip", TestName = "ExtensionNotAllowed")]
    [TestCase(@"C:\data\noextension", TestName = "NoExtension")]
    [TestCase(@"C:\data\evil.exe:note.txt", TestName = "StreamSyntaxWithAllowedExtension")]
    [TestCase(@"C:\data\x.txt:evil.exe", TestName = "StreamSyntax")]
    [TestCase(@"C:\data\x.exe::$DATA", TestName = "DataStream")]
    [TestCase(@"\\?\C:\data\a.txt", TestName = "ExtendedDevicePath")]
    [TestCase(@"\\.\C:\data\a.txt", TestName = "DevicePath")]
    [TestCase(@"\??\C:\data\a.txt", TestName = "NtDevicePath")]
    [TestCase(@"\??\UNC\server\data\a.txt", TestName = "NtUncDevicePath")]
    [TestCase("//?/C:/data/a.txt", TestName = "ForwardSlashDevicePath")]
    [TestCase(@"relative\a.txt", TestName = "Relative")]
    [TestCase("", TestName = "Blank")]
    [TestCase("C:\\data\\a\u0001.txt", TestName = "ControlCharacter")]
    public async Task OpenFileAsync_RejectedPath_DoesNotStartAsync(string path) {
        ShellExternalLauncher target = CreateFileSut(new FakeSelector(), [".txt"]);

        ExternalLaunchStatus result = await target.OpenFileAsync(path);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Rejected));
            Assert.That(starter.Targets, Is.Empty);
            Assert.That(logger.Entries.Single().EventId.Id, Is.EqualTo(4814));
            Assert.That(logger.Entries.Single().Message, Does.Not.Contain("data"));
        }
    }

    [TestCase(@"C:\data\missing.txt")]
    [TestCase(@"C:\data\folder.txt")]
    public async Task OpenFileAsync_NotAFile_ReturnsNotFoundAndDoesNotStartAsync(string path) {
        ShellExternalLauncher target = CreateFileSut(new FakeSelector(), [".txt"]);

        ExternalLaunchStatus result = await target.OpenFileAsync(path);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.NotFound));
            Assert.That(starter.Targets, Is.Empty);
        }
    }

    [TestCase(@"C:\data\報表,二.xlsx")]
    [TestCase(@"C:\data\program.exe")]
    [TestCase(@"C:\data\folder.txt")]
    public async Task ShowInFolderAsync_ExistingItem_SelectsSamePathOnStaThreadAsync(string path) {
        FakeSelector selector = new();
        ShellExternalLauncher target = CreateFileSut(selector, []);

        ExternalLaunchStatus result = await target.ShowInFolderAsync(path);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Started));
            Assert.That(selector.Paths, Is.EqualTo(new[] { path }));
            Assert.That(selector.Apartment, Is.EqualTo(ApartmentState.STA));
            Assert.That(starter.Targets, Is.Empty);
        }
    }

    [TestCase(@"C:\data\missing.txt", ExternalLaunchStatus.NotFound)]
    [TestCase(@"relative\a.txt", ExternalLaunchStatus.Rejected)]
    [TestCase(@"\\?\C:\data\a.txt", ExternalLaunchStatus.Rejected)]
    [TestCase(@"\??\UNC\server\data\a.txt", ExternalLaunchStatus.Rejected)]
    public async Task ShowInFolderAsync_UnusablePath_DoesNotSelectAsync(string path, ExternalLaunchStatus expected) {
        FakeSelector selector = new();
        ShellExternalLauncher target = CreateFileSut(selector, []);

        ExternalLaunchStatus result = await target.ShowInFolderAsync(path);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(expected));
            Assert.That(selector.Paths, Is.Empty);
        }
    }

    [Test]
    public async Task ShowInFolderAsync_SelectorFails_ReturnsFailedAndLogsWithoutPathAsync() {
        FakeSelector selector = new() { Result = unchecked((int)0x80070002) };
        ShellExternalLauncher target = CreateFileSut(selector, []);

        ExternalLaunchStatus result = await target.ShowInFolderAsync(@"C:\data\a.txt");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(ExternalLaunchStatus.Failed));
            Assert.That(logger.Of(LogLevel.Warning).Single().EventId.Id, Is.EqualTo(4815));
            Assert.That(logger.Of(LogLevel.Warning).Single().Message, Does.Not.Contain("a.txt"));
        }
    }

    [Test]
    public void FileMethods_NullPath_ThrowArgumentNullExceptionSynchronously() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => sut.OpenFileAsync(null!));
            Assert.Throws<ArgumentNullException>(() => sut.ShowInFolderAsync(null!));
        }
    }

    [Test]
    public async Task FileMethods_CancelledToken_ReturnCanceledTasksAsync() {
        FakeSelector selector = new();
        ShellExternalLauncher target = CreateFileSut(selector, [".txt"]);
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();

        Task<ExternalLaunchStatus> open = target.OpenFileAsync(@"C:\data\a.txt", cancellation.Token);
        Task<ExternalLaunchStatus> show = target.ShowInFolderAsync(@"C:\data\a.txt", cancellation.Token);

        await Assert.CatchAsync<OperationCanceledException>(async () => await open);
        await Assert.CatchAsync<OperationCanceledException>(async () => await show);
        using (Assert.EnterMultipleScope()) {
            Assert.That(starter.Targets, Is.Empty);
            Assert.That(selector.Paths, Is.Empty);
        }
    }

    // 假的檔案系統：folder.txt 是資料夾，missing.txt 不存在，其他都是檔案。
    private ShellExternalLauncher CreateFileSut(FakeSelector selector, string[] allowedExtensions) {
        return new ShellExternalLauncher(
            starter,
            path => path.EndsWith("folder.txt", StringComparison.Ordinal),
            new ExternalLauncherOptions { AllowedFileExtensions = allowedExtensions },
            logger,
            path => !path.EndsWith("folder.txt", StringComparison.Ordinal) && !path.EndsWith("missing.txt", StringComparison.Ordinal),
            selector
        );
    }

    private static IEnumerable<TestCaseData> StartFailures() {
        yield return new TestCaseData(new Win32Exception("x")).SetArgDisplayNames("Win32Exception");
        yield return new TestCaseData(new InvalidOperationException("x")).SetArgDisplayNames("InvalidOperationException");
        yield return new TestCaseData(new PlatformNotSupportedException("x")).SetArgDisplayNames("PlatformNotSupportedException");
        yield return new TestCaseData(new FileNotFoundException("x")).SetArgDisplayNames("FileNotFoundException");
    }

    private sealed class FakeSelector : IFolderItemSelector {
        public List<string> Paths { get; } = [];

        public ApartmentState? Apartment { get; private set; }

        public int Result { get; set; }

        public int Select(string path) {
            Paths.Add(path);
            Apartment = Thread.CurrentThread.GetApartmentState();
            return Result;
        }
    }

    private sealed class FakeStarter : IShellProcessStarter {
        public List<string> Targets { get; } = [];

        public Exception? Failure { get; set; }

        public void Start(string target) {
            if (Failure is not null) {
                throw Failure;
            }

            Targets.Add(target);
        }
    }
}
