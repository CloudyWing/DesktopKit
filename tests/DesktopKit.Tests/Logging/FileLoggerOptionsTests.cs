using System.Text;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Logging;

[TestFixture]
public sealed class FileLoggerOptionsTests {
    private string workDirectory = null!;

    [SetUp]
    public void SetUp() {
        // 驗證失敗時不得建立任何檔案或目錄，因此工作目錄刻意不預先建立。
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
    }

    [Test]
    public void Defaults_MatchDocumentedValues() {
        FileLoggerOptions options = new() { FilePath = Path.Combine(workDirectory, "app.log") };

        using (Assert.EnterMultipleScope()) {
            Assert.That(options.MaxFileBytes, Is.EqualTo(1048576));
            Assert.That(options.RetainedFileCount, Is.EqualTo(1));
            Assert.That(options.Encoding.GetPreamble(), Is.Empty);
            Assert.That(options.MinimumLevel, Is.EqualTo(LogLevel.Trace));
            Assert.That(options.ExceptionFormatter, Is.Null);
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("relative.log")]
    [TestCase("logs\\app.log")]
    public void Constructor_FilePathBlankOrNotFullyQualified_ThrowsArgumentException(string filePath) {
        FileLoggerOptions options = new() { FilePath = filePath };

        Assert.Throws<ArgumentException>(() => new FileLoggerProvider(options));
    }

    [TestCase(0L)]
    [TestCase(-1L)]
    public void Constructor_MaxFileBytesNotPositive_ThrowsArgumentOutOfRangeException(long maxFileBytes) {
        FileLoggerOptions options = new() { FilePath = Path.Combine(workDirectory, "app.log"), MaxFileBytes = maxFileBytes };

        Assert.Throws<ArgumentOutOfRangeException>(() => new FileLoggerProvider(options));
        Assert.That(Directory.Exists(workDirectory), Is.False);
    }

    [Test]
    public void Constructor_NegativeRetainedFileCount_ThrowsArgumentOutOfRangeException() {
        FileLoggerOptions options = new() { FilePath = Path.Combine(workDirectory, "app.log"), RetainedFileCount = -1 };

        Assert.Throws<ArgumentOutOfRangeException>(() => new FileLoggerProvider(options));
        Assert.That(Directory.Exists(workDirectory), Is.False);
    }

    [Test]
    public void Constructor_NullEncoding_ThrowsArgumentNullException() {
        FileLoggerOptions options = new() { FilePath = Path.Combine(workDirectory, "app.log"), Encoding = null! };

        Assert.Throws<ArgumentNullException>(() => new FileLoggerProvider(options));
        Assert.That(Directory.Exists(workDirectory), Is.False);
    }

    [Test]
    public void Constructor_NullOptions_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => new FileLoggerProvider(null!));
    }

    [Test]
    public void Constructor_ValidOptions_DoesNotTouchDisk() {
        FileLoggerOptions options = new() { FilePath = Path.Combine(workDirectory, "logs", "app.log") };

        using FileLoggerProvider provider = new(options);

        Assert.That(Directory.Exists(workDirectory), Is.False);
    }

    [Test]
    public void Constructor_OptionsModifiedAfterwards_DoesNotAffectProvider() {
        string logPath = Path.Combine(workDirectory, "app.log");
        FileLoggerOptions options = new() { FilePath = logPath, MinimumLevel = LogLevel.Error };
        using FileLoggerProvider provider = new(options);

        options.MinimumLevel = LogLevel.Trace;
        options.FilePath = Path.Combine(workDirectory, "other.log");

        Assert.That(provider.CreateLogger("Cat").IsEnabled(LogLevel.Information), Is.False);
    }

    [Test]
    public void Constructor_CustomEncoding_IsAccepted() {
        FileLoggerOptions options = new() { FilePath = Path.Combine(workDirectory, "app.log"), Encoding = Encoding.Unicode };

        Assert.DoesNotThrow(() => new FileLoggerProvider(options).Dispose());
    }
}
