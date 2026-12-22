using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Logging;

[TestFixture]
public sealed partial class FileLoggerProviderTests {
    private const string Timestamp = "2026-01-02T03:04:05.678Z";

    private string workDirectory = null!;
    private string logPath = null!;
    private FakeTimeProvider timeProvider = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        logPath = Path.Combine(workDirectory, "logs", "app.log");
        timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 1, 2, 3, 4, 5, 678, TimeSpan.Zero));
    }

    [TearDown]
    public void TearDown() {
        if (Directory.Exists(workDirectory)) {
            Directory.Delete(workDirectory, recursive: true);
        }
    }

    [Test]
    public void Log_Information_WritesHeaderLineWithTimestampLevelCategoryEventIdAndMessage() {
        using FileLoggerProvider provider = CreateProvider();
        ILogger logger = provider.CreateLogger("Some.Category");

        logger.Log(LogLevel.Information, new EventId(7), "hello", null, (state, _) => state);

        Assert.That(File.ReadAllText(logPath), Is.EqualTo($"{Timestamp} Information Some.Category[7] hello{Environment.NewLine}"));
    }

    [Test]
    public void Log_MessageWithLineBreaks_ReplacesThemWithSingleSpace() {
        using FileLoggerProvider provider = CreateProvider();
        ILogger logger = provider.CreateLogger("Cat");

        logger.Log(LogLevel.Warning, default, "line1\r\nline2\nline3", null, (state, _) => state);

        Assert.That(File.ReadAllText(logPath), Is.EqualTo($"{Timestamp} Warning Cat[0] line1 line2 line3{Environment.NewLine}"));
    }

    [Test]
    public void Log_FormatterReturnsNull_WritesEmptyMessageAndDoesNotThrow() {
        using FileLoggerProvider provider = CreateProvider();
        ILogger logger = provider.CreateLogger("Cat");

        Assert.DoesNotThrow(() => logger.Log(LogLevel.Information, new EventId(2), "state", null, (_, _) => null!));

        Assert.That(File.ReadAllText(logPath), Is.EqualTo($"{Timestamp} Information Cat[2] {Environment.NewLine}"));
    }

    [Test]
    public void Log_WithException_AppendsIndentedExceptionLinesAfterHeader() {
        using FileLoggerProvider provider = CreateProvider();
        ILogger logger = provider.CreateLogger("Cat");
        Exception exception = Throw();

        logger.Log(LogLevel.Error, new EventId(3), "failed", exception, (state, _) => state);

        string[] lines = File.ReadAllText(logPath).Split(Environment.NewLine);
        using (Assert.EnterMultipleScope()) {
            Assert.That(lines[0], Is.EqualTo($"{Timestamp} Error Cat[3] failed"));
            Assert.That(lines.Skip(1).Where(line => line.Length > 0), Is.Not.Empty);
            Assert.That(lines.Skip(1).Where(line => line.Length > 0), Has.All.StartsWith("    "));
            Assert.That(lines[1], Does.Contain(nameof(InvalidOperationException)));
            Assert.That(lines[^1], Is.Empty);
        }
    }

    [Test]
    public void Log_ThaiBuddhistCurrentCulture_StillWritesGregorianYear() {
        CultureInfo original = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            using FileLoggerProvider provider = CreateProvider();

            provider.CreateLogger("Cat").Log(LogLevel.Information, new EventId(1234), "x", null, (state, _) => state);

            Assert.That(File.ReadAllText(logPath), Does.StartWith("2026-01-02T03:04:05.678Z Information Cat[1234] x"));
        } finally {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Test]
    public void Log_EachLevel_WritesLevelName() {
        using FileLoggerProvider provider = CreateProvider();
        ILogger logger = provider.CreateLogger("Cat");

        foreach (LogLevel level in new[] { LogLevel.Trace, LogLevel.Debug, LogLevel.Information, LogLevel.Warning, LogLevel.Error, LogLevel.Critical }) {
            logger.Log(level, default, "m", null, (state, _) => state);
        }

        string[] levelNames = [.. File.ReadAllLines(logPath).Select(line => line.Split(' ')[1])];
        Assert.That(levelNames, Is.EqualTo(new[] { "Trace", "Debug", "Information", "Warning", "Error", "Critical" }));
    }

    [Test]
    public void Log_MinimumLevelWarning_WritesOnlyWarningAndAbove() {
        using FileLoggerProvider provider = CreateProvider(options => options.MinimumLevel = LogLevel.Warning);
        ILogger logger = provider.CreateLogger("Cat");

        logger.Log(LogLevel.Information, default, "info", null, (state, _) => state);
        logger.Log(LogLevel.Warning, default, "warn", null, (state, _) => state);
        logger.Log(LogLevel.Error, default, "error", null, (state, _) => state);

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.ReadAllLines(logPath), Has.Length.EqualTo(2));
            Assert.That(logger.IsEnabled(LogLevel.Information), Is.False);
            Assert.That(logger.IsEnabled(LogLevel.Warning), Is.True);
            Assert.That(logger.IsEnabled(LogLevel.None), Is.False);
        }
    }

    [Test]
    public void Log_MinimumLevelNone_WritesNothing() {
        using FileLoggerProvider provider = CreateProvider(options => options.MinimumLevel = LogLevel.None);

        provider.CreateLogger("Cat").Log(LogLevel.Critical, default, "x", null, (state, _) => state);

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.Exists(logPath), Is.False);
            Assert.That(provider.CreateLogger("Cat").IsEnabled(LogLevel.Critical), Is.False);
        }
    }

    [Test]
    public void Log_DefaultMinimumLevel_EnablesTrace() {
        using FileLoggerProvider provider = CreateProvider();

        Assert.That(provider.CreateLogger("Cat").IsEnabled(LogLevel.Trace), Is.True);
    }

    [Test]
    public void Log_FirstRecord_CreatesDirectoryAndFileAndConstructionDoesNot() {
        using FileLoggerProvider provider = CreateProvider();
        bool existedBefore = Directory.Exists(workDirectory);

        provider.CreateLogger("Cat").Log(LogLevel.Information, default, "x", null, (state, _) => state);

        using (Assert.EnterMultipleScope()) {
            Assert.That(existedBefore, Is.False);
            Assert.That(File.Exists(logPath), Is.True);
        }
    }

    [Test]
    public void BeginScope_AnyState_ReturnsNull() {
        using FileLoggerProvider provider = CreateProvider();

        Assert.That(provider.CreateLogger("Cat").BeginScope("scope"), Is.Null);
    }

    [Test]
    public void Log_ConcurrentWriters_DoNotInterleaveLines() {
        using FileLoggerProvider provider = CreateProvider();
        ILogger logger = provider.CreateLogger("Cat");

        Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 8 }, thread => {
            for (int i = 0; i < 50; i++) {
                logger.Log(LogLevel.Information, new EventId(thread), $"message-{thread}-{i}", null, (state, _) => state);
            }
        });

        string[] lines = File.ReadAllLines(logPath);
        using (Assert.EnterMultipleScope()) {
            Assert.That(lines, Has.Length.EqualTo(400));
            Assert.That(lines, Has.All.Matches(HeaderPattern()));
        }
    }

    [Test]
    public void Log_FilePathIsDirectory_DoesNotThrow() {
        Directory.CreateDirectory(logPath);
        using FileLoggerProvider provider = CreateProvider();

        Assert.DoesNotThrow(() => provider.CreateLogger("Cat").Log(LogLevel.Information, default, "x", null, (state, _) => state));
    }

    [Test]
    public void Log_AfterDispose_DoesNotWriteOrThrow() {
        FileLoggerProvider provider = CreateProvider();
        ILogger logger = provider.CreateLogger("Cat");
        logger.Log(LogLevel.Information, default, "before", null, (state, _) => state);
        byte[] before = File.ReadAllBytes(logPath);

        provider.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.DoesNotThrow(() => logger.Log(LogLevel.Information, default, "after", null, (state, _) => state));
            Assert.That(File.ReadAllBytes(logPath), Is.EqualTo(before));
            Assert.DoesNotThrow(provider.Dispose);
        }
    }

    [Test]
    public void Dispose_BeforeAnyRecord_DoesNotTouchDisk() {
        FileLoggerProvider provider = CreateProvider();

        provider.Dispose();

        Assert.That(Directory.Exists(workDirectory), Is.False);
    }

    [Test]
    public void Log_Utf8Encoding_WritesChineseMessageWithoutBom() {
        using FileLoggerProvider provider = CreateProvider();

        provider.CreateLogger("Cat").Log(LogLevel.Information, default, "設定已儲存", null, (state, _) => state);

        byte[] bytes = File.ReadAllBytes(logPath);
        using (Assert.EnterMultipleScope()) {
            Assert.That(bytes.Take(3), Is.Not.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));
            Assert.That(Encoding.UTF8.GetString(bytes), Does.Contain("設定已儲存"));
        }
    }

    private FileLoggerProvider CreateProvider(Action<FileLoggerOptions>? configure = null) {
        FileLoggerOptions options = new() { FilePath = logPath };
        configure?.Invoke(options);
        return new FileLoggerProvider(options, timeProvider);
    }

    private static InvalidOperationException Throw() {
        try {
            ThrowCore();
            return new InvalidOperationException("unreachable");
        } catch (InvalidOperationException exception) {
            return exception;
        }
    }

    private static void ThrowCore() {
        throw new InvalidOperationException("boom");
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z Information Cat\[\d+\] message-\d+-\d+$")]
    private static partial Regex HeaderPattern();

    [Test]
    public void Log_AfterDispose_IsDisabledAndDoesNotInvokeFormatter() {
        FileLoggerProvider provider = CreateProvider();
        ILogger logger = provider.CreateLogger("Cat");
        provider.Dispose();
        int formatterCalls = 0;

        Assert.DoesNotThrow(() => logger.Log<string>(LogLevel.Error, default, "x", null, (_, _) => {
            formatterCalls++;
            throw new InvalidOperationException("formatter must not run");
        }));

        using (Assert.EnterMultipleScope()) {
            Assert.That(formatterCalls, Is.Zero);
            Assert.That(logger.IsEnabled(LogLevel.Error), Is.False);
            Assert.That(File.Exists(logPath), Is.False);
        }
    }

    [Test]
    public void Log_DefaultExceptionFormatter_WritesExceptionToStringIndented() {
        using FileLoggerProvider provider = CreateProvider();
        Exception exception = Throw();

        LogError(provider, exception);

        Assert.That(File.ReadAllText(logPath), Is.EqualTo(ExpectedRecord(exception.ToString())));
    }

    [Test]
    public void Log_ExceptionFormatter_ReplacesExceptionTextWithIndentedLines() {
        Exception exception = Throw();
        Exception? received = null;
        using FileLoggerProvider provider = CreateProvider(options => options.ExceptionFormatter = value => {
            received = value;
            return "first\r\nsecond\nthird";
        });

        LogError(provider, exception);

        using (Assert.EnterMultipleScope()) {
            Assert.That(received, Is.SameAs(exception));
            Assert.That(File.ReadAllText(logPath), Is.EqualTo(ExpectedRecord("first\nsecond\nthird")));
        }
    }

    [Test]
    public void Log_ExceptionFormatterReturnsEmpty_WritesHeaderOnly() {
        using FileLoggerProvider provider = CreateProvider(options => options.ExceptionFormatter = _ => "");

        LogError(provider, Throw());

        Assert.That(File.ReadAllText(logPath), Is.EqualTo($"{Timestamp} Error Cat[3] failed{Environment.NewLine}"));
    }

    [Test]
    public void Log_ExceptionFormatterThrows_WritesOnlyTypeNameAndDoesNotThrow() {
        using FileLoggerProvider provider = CreateProvider(options => options.ExceptionFormatter =
            _ => throw new FormatException("formatter failed"));

        Assert.DoesNotThrow(() => LogError(provider, Throw()));

        Assert.That(File.ReadAllText(logPath), Is.EqualTo(ExpectedRecord("System.InvalidOperationException")));
    }

    [Test]
    public void Log_ExceptionFormatterReturnsNull_WritesOnlyTypeName() {
        using FileLoggerProvider provider = CreateProvider(options => options.ExceptionFormatter = _ => null);

        LogError(provider, Throw());

        Assert.That(File.ReadAllText(logPath), Is.EqualTo(ExpectedRecord("System.InvalidOperationException")));
    }

    [Test]
    public void Log_WithoutException_DoesNotCallExceptionFormatter() {
        int calls = 0;
        using FileLoggerProvider provider = CreateProvider(options => options.ExceptionFormatter = _ => {
            calls++;
            return "x";
        });

        provider.CreateLogger("Cat").Log(LogLevel.Information, default, "m", null, (state, _) => state);

        Assert.That(calls, Is.Zero);
    }

    [Test]
    public void Log_ExceptionFormatter_RunsOutsideProviderLock() {
        FileLoggerProvider? current = null;
        bool otherWriteCompleted = false;
        using FileLoggerProvider provider = CreateProvider(options => options.ExceptionFormatter = _ => {
            // 鎖可由同一執行緒重入，必須由另一條執行緒寫入才能分辨委派是否在鎖內。
            Thread writer = new(() => current!.CreateLogger("Other")
                .Log(LogLevel.Information, default, "from other thread", null, (state, _) => state));
            writer.IsBackground = true;
            writer.Start();
            otherWriteCompleted = writer.Join(TimeSpan.FromSeconds(5));
            return "formatted";
        });
        current = provider;

        LogError(provider, Throw());

        Assert.That(otherWriteCompleted, Is.True);
    }

    [Test]
    public void Log_ExceptionFormatterChangedAfterConstruction_UsesCopiedDelegate() {
        FileLoggerOptions options = new() { FilePath = logPath, ExceptionFormatter = _ => "original" };
        using FileLoggerProvider provider = new(options, timeProvider);
        options.ExceptionFormatter = _ => "changed";

        LogError(provider, Throw());

        Assert.That(File.ReadAllText(logPath), Is.EqualTo(ExpectedRecord("original")));
    }

    private static void LogError(FileLoggerProvider provider, Exception exception) {
        provider.CreateLogger("Cat").Log(LogLevel.Error, new EventId(3), "failed", exception, (state, _) => state);
    }

    private static string ExpectedRecord(string exceptionText) {
        IEnumerable<string> lines = exceptionText.ReplaceLineEndings("\n").Split('\n').Select(line => "    " + line);
        return string.Concat(
            lines.Prepend($"{Timestamp} Error Cat[3] failed").Select(line => line + Environment.NewLine)
        );
    }
}
