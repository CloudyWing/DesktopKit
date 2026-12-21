using Microsoft.Extensions.Logging;
using System.IO;
using System.Security;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class WorkingDirectoryGuardTests {
    private const string AppDirectory = @"C:\Apps\App";
    private const string Fallback = @"C:\Users\me";

    [TestCase(@"C:\Apps\App")]
    [TestCase(@"C:\Apps\App\")]
    [TestCase(@"C:\Apps\App\sub\dir")]
    [TestCase(@"c:\apps\app\SUB")]
    public void ResolveReplacement_CurrentInsideApplication_ReturnsFallback(string current) {
        string? result = WorkingDirectoryGuard.ResolveReplacement(current, @"C:\Apps\App\", Fallback, _ => true);

        Assert.That(result, Is.EqualTo(Fallback));
    }

    [Test]
    public void Apply_EnabledAndInside_SetsCurrentDirectoryToFallbackAndReturnsTrue() {
        string current = AppDirectory;

        bool result = WorkingDirectoryGuard.Apply(
            Options(),
            null,
            () => current,
            directory => current = directory,
            _ => true
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(current, Is.EqualTo(Fallback));
        }
    }

    [Test]
    public void Apply_EnabledAndOutside_DoesNothingAndReturnsFalse() {
        string current = @"C:\Other";

        bool result = WorkingDirectoryGuard.Apply(
            Options(),
            null,
            () => current,
            directory => current = directory,
            _ => true
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(current, Is.EqualTo(@"C:\Other"));
        }
    }

    [Test]
    public void Apply_CustomApplicationDirectory_IsUsed() {
        string current = @"D:\Install\Root\current";
        WorkingDirectoryOptions options = new() {
            IsEnabled = true,
            ApplicationDirectory = @"D:\Install\Root",
            FallbackDirectory = Fallback
        };

        bool result = WorkingDirectoryGuard.Apply(options, null, () => current, directory => current = directory, _ => true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(current, Is.EqualTo(Fallback));
        }
    }

    [Test]
    public void Apply_Default_DoesNothingAndDoesNotReadDirectories() {
        int calls = 0;

        bool result = WorkingDirectoryGuard.Apply(
            new WorkingDirectoryOptions(),
            null,
            () => {
                calls++;
                return AppDirectory;
            },
            _ => calls++,
            _ => {
                calls++;
                return true;
            }
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(calls, Is.EqualTo(0));
            Assert.That(new WorkingDirectoryOptions().IsEnabled, Is.False);
        }
    }

    [Test]
    public void ResolveReplacement_SiblingDirectoryWithSamePrefix_ReturnsNull() {
        string? result = WorkingDirectoryGuard.ResolveReplacement(@"C:\Apps\App2", AppDirectory, Fallback, _ => true);

        Assert.That(result, Is.Null);
    }

    [TestCase(null, true)]
    [TestCase("", true)]
    [TestCase("   ", true)]
    [TestCase(@"C:\Users\me", false)]
    public void ResolveReplacement_FallbackMissingOrBlank_ReturnsNull(string? fallback, bool exists) {
        string? result = WorkingDirectoryGuard.ResolveReplacement(AppDirectory, AppDirectory, fallback, _ => exists);

        Assert.That(result, Is.Null);
    }

    [Test]
    public void ResolveReplacement_CurrentOutside_ReturnsNull() {
        string? result = WorkingDirectoryGuard.ResolveReplacement(@"C:\Elsewhere", AppDirectory, Fallback, _ => true);

        Assert.That(result, Is.Null);
    }

    [TestCaseSource(nameof(SetterFailures))]
    public void Apply_SetterThrows_KeepsDirectoryAndReturnsFalseAndLogsEvent4862(Exception failure) {
        string current = AppDirectory;
        RecordingLogger logger = new();

        bool result = WorkingDirectoryGuard.Apply(
            Options(),
            logger,
            () => current,
            _ => throw failure,
            _ => true
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(current, Is.EqualTo(AppDirectory));
            Assert.That(logger.EventIds, Does.Contain(4862));
        }
    }

    [Test]
    public void Apply_NullOptions_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => WorkingDirectoryGuard.Apply(null!));
    }

    private static WorkingDirectoryOptions Options() {
        return new WorkingDirectoryOptions { IsEnabled = true, ApplicationDirectory = AppDirectory, FallbackDirectory = Fallback };
    }

    private static IEnumerable<TestCaseData> SetterFailures() {
        yield return new TestCaseData(new ArgumentException("x")).SetArgDisplayNames("ArgumentException");
        yield return new TestCaseData(new NotSupportedException("x")).SetArgDisplayNames("NotSupportedException");
        yield return new TestCaseData(new IOException("x")).SetArgDisplayNames("IOException");
        yield return new TestCaseData(new UnauthorizedAccessException("x")).SetArgDisplayNames("UnauthorizedAccessException");
        yield return new TestCaseData(new SecurityException("x")).SetArgDisplayNames("SecurityException");
    }

    /// <summary>
    /// 記錄事件識別的非泛型測試用記錄器，供只接受 <see cref="ILogger" /> 的靜態類別使用。
    /// </summary>
    private sealed class RecordingLogger : ILogger {
        private readonly List<int> eventIds = [];

        internal IReadOnlyList<int> EventIds => eventIds;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) {
            eventIds.Add(eventId.Id);
        }
    }
}
