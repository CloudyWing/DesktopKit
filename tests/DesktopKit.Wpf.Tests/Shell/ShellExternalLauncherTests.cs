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

    private static IEnumerable<TestCaseData> StartFailures() {
        yield return new TestCaseData(new Win32Exception("x")).SetArgDisplayNames("Win32Exception");
        yield return new TestCaseData(new InvalidOperationException("x")).SetArgDisplayNames("InvalidOperationException");
        yield return new TestCaseData(new PlatformNotSupportedException("x")).SetArgDisplayNames("PlatformNotSupportedException");
        yield return new TestCaseData(new FileNotFoundException("x")).SetArgDisplayNames("FileNotFoundException");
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
