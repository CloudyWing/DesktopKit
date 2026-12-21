using System.Text;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Logging;

[TestFixture]
public sealed class FileLoggerRotationTests {
    private string workDirectory = null!;
    private string logPath = null!;
    private FakeTimeProvider timeProvider = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
        logPath = Path.Combine(workDirectory, "app.log");
        timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 1, 2, 3, 4, 5, 678, TimeSpan.Zero));
    }

    [TearDown]
    public void TearDown() {
        Directory.Delete(workDirectory, recursive: true);
    }

    [Test]
    public void Log_ReachingLimitExactly_DoesNotRotateAndRotatesBeforeNextRecord() {
        long recordBytes = Encoding.UTF8.GetByteCount(Record("m1"));
        using FileLoggerProvider provider = CreateProvider(options => options.MaxFileBytes = recordBytes * 2);
        ILogger logger = provider.CreateLogger("Cat");

        Write(logger, "m1");
        Write(logger, "m2");
        bool rotatedAfterTwo = File.Exists(logPath + ".1");
        Write(logger, "m3");

        using (Assert.EnterMultipleScope()) {
            Assert.That(rotatedAfterTwo, Is.False);
            Assert.That(File.ReadAllText(logPath), Is.EqualTo(Record("m3")));
            Assert.That(File.ReadAllText(logPath + ".1"), Is.EqualTo(Record("m1") + Record("m2")));
        }
    }

    [Test]
    public void Log_RetainedThree_KeepsThreeOldFilesOrderedByAge() {
        long recordBytes = Encoding.UTF8.GetByteCount(Record("m1"));
        using FileLoggerProvider provider = CreateProvider(options => {
            options.MaxFileBytes = recordBytes;
            options.RetainedFileCount = 3;
        });
        ILogger logger = provider.CreateLogger("Cat");

        foreach (string message in new[] { "m1", "m2", "m3", "m4", "m5" }) {
            Write(logger, message);
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.ReadAllText(logPath), Is.EqualTo(Record("m5")));
            Assert.That(File.ReadAllText(logPath + ".1"), Is.EqualTo(Record("m4")));
            Assert.That(File.ReadAllText(logPath + ".2"), Is.EqualTo(Record("m3")));
            Assert.That(File.ReadAllText(logPath + ".3"), Is.EqualTo(Record("m2")));
            Assert.That(File.Exists(logPath + ".4"), Is.False);
        }
    }

    [Test]
    public void Log_DefaultRetained_KeepsOnlyOneOldFileAndOverwritesIt() {
        long recordBytes = Encoding.UTF8.GetByteCount(Record("m1"));
        using FileLoggerProvider provider = CreateProvider(options => options.MaxFileBytes = recordBytes);
        ILogger logger = provider.CreateLogger("Cat");

        foreach (string message in new[] { "m1", "m2", "m3" }) {
            Write(logger, message);
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.ReadAllText(logPath), Is.EqualTo(Record("m3")));
            Assert.That(File.ReadAllText(logPath + ".1"), Is.EqualTo(Record("m2")));
            Assert.That(File.Exists(logPath + ".2"), Is.False);
        }
    }

    [Test]
    public void Log_RetainedZero_DeletesOldFileOnRotation() {
        long recordBytes = Encoding.UTF8.GetByteCount(Record("m1"));
        using FileLoggerProvider provider = CreateProvider(options => {
            options.MaxFileBytes = recordBytes;
            options.RetainedFileCount = 0;
        });
        ILogger logger = provider.CreateLogger("Cat");

        Write(logger, "m1");
        Write(logger, "m2");

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.ReadAllText(logPath), Is.EqualTo(Record("m2")));
            Assert.That(File.Exists(logPath + ".1"), Is.False);
        }
    }

    [Test]
    public void Log_RecordLargerThanLimit_WritesToEmptyFileThenRotatesOnNext() {
        using FileLoggerProvider provider = CreateProvider(options => options.MaxFileBytes = 10);
        ILogger logger = provider.CreateLogger("Cat");

        Write(logger, "first record is larger than the limit");
        bool rotatedAfterFirst = File.Exists(logPath + ".1");
        Write(logger, "second");

        using (Assert.EnterMultipleScope()) {
            Assert.That(rotatedAfterFirst, Is.False);
            Assert.That(File.ReadAllText(logPath + ".1"), Is.EqualTo(Record("first record is larger than the limit")));
            Assert.That(File.ReadAllText(logPath), Is.EqualTo(Record("second")));
        }
    }

    [Test]
    public void Log_ChineseRecords_RotateByByteCountNotCharacterCount() {
        long recordBytes = Encoding.UTF8.GetByteCount(Record("訊息甲乙丙"));
        using FileLoggerProvider provider = CreateProvider(options => options.MaxFileBytes = recordBytes * 2);
        ILogger logger = provider.CreateLogger("Cat");

        Write(logger, "訊息甲乙丙");
        Write(logger, "訊息丁戊己");
        bool rotatedAfterTwo = File.Exists(logPath + ".1");
        Write(logger, "訊息庚辛壬");

        using (Assert.EnterMultipleScope()) {
            Assert.That(rotatedAfterTwo, Is.False);
            Assert.That(File.ReadAllText(logPath), Is.EqualTo(Record("訊息庚辛壬")));
        }
    }

    [Test]
    public void Log_UpdatedLengthAfterExternalDelete_DoesNotRotateOnStaleLength() {
        long recordBytes = Encoding.UTF8.GetByteCount(Record("m1"));
        using FileLoggerProvider provider = CreateProvider(options => options.MaxFileBytes = recordBytes * 2);
        ILogger logger = provider.CreateLogger("Cat");
        Write(logger, "m1");
        Write(logger, "m2");
        File.Delete(logPath);

        Write(logger, "m3");

        using (Assert.EnterMultipleScope()) {
            Assert.That(File.ReadAllText(logPath), Is.EqualTo(Record("m3")));
            Assert.That(File.Exists(logPath + ".1"), Is.False);
        }
    }

    [Test]
    public void Log_Utf8WithBom_WritesBomOnlyOnce() {
        using FileLoggerProvider provider = CreateProvider(options => options.Encoding = new UTF8Encoding(true));
        ILogger logger = provider.CreateLogger("Cat");

        Write(logger, "m1");
        Write(logger, "m2");
        Write(logger, "m3");

        byte[] bytes = File.ReadAllBytes(logPath);
        int bomCount = CountOccurrences(bytes, [0xEF, 0xBB, 0xBF]);
        using (Assert.EnterMultipleScope()) {
            Assert.That(bytes.Take(3), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));
            Assert.That(bomCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Rotate_TargetSlotIsDirectory_StillAppendsAndDoesNotThrow() {
        long recordBytes = Encoding.UTF8.GetByteCount(Record("m1"));
        Directory.CreateDirectory(logPath + ".1");
        using FileLoggerProvider provider = CreateProvider(options => options.MaxFileBytes = recordBytes);
        ILogger logger = provider.CreateLogger("Cat");
        Write(logger, "m1");

        Assert.DoesNotThrow(() => Write(logger, "m2"));

        Assert.That(File.ReadAllText(logPath), Is.EqualTo(Record("m1") + Record("m2")));
    }

    private FileLoggerProvider CreateProvider(Action<FileLoggerOptions> configure) {
        FileLoggerOptions options = new() { FilePath = logPath };
        configure(options);
        return new FileLoggerProvider(options, timeProvider);
    }

    private static void Write(ILogger logger, string message) {
        logger.Log(LogLevel.Information, default, message, null, (state, _) => state);
    }

    private static string Record(string message) {
        return $"2026-01-02T03:04:05.678Z Information Cat[0] {message}{Environment.NewLine}";
    }

    private static int CountOccurrences(byte[] haystack, byte[] needle) {
        int count = 0;
        for (int i = 0; i <= haystack.Length - needle.Length; i++) {
            if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle)) {
                count++;
            }
        }

        return count;
    }
}
