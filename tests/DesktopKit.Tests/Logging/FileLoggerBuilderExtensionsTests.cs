using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Logging;

[TestFixture]
public sealed class FileLoggerBuilderExtensionsTests {
    private string workDirectory = null!;
    private string logPath = null!;

    [SetUp]
    public void SetUp() {
        workDirectory = Path.Combine(Path.GetTempPath(), "DesktopKitTests", Guid.NewGuid().ToString("N"));
        logPath = Path.Combine(workDirectory, "logs", "app.log");
    }

    [TearDown]
    public void TearDown() {
        if (Directory.Exists(workDirectory)) {
            Directory.Delete(workDirectory, recursive: true);
        }
    }

    [Test]
    public void AddDesktopKitFileLogger_Registered_ResolvesProviderAndWritesRecords() {
        ServiceCollection services = new();
        TestLoggingBuilder builder = new(services);
        bool existedAfterRegistration;

        builder.AddDesktopKitFileLogger(logPath);
        existedAfterRegistration = Directory.Exists(workDirectory);
        using ServiceProvider provider = services.BuildServiceProvider();
        ILoggerProvider loggerProvider = provider.GetServices<ILoggerProvider>().Single();
        loggerProvider.CreateLogger("Cat").Log(LogLevel.Information, default, "hello", null, (state, _) => state);

        using (Assert.EnterMultipleScope()) {
            Assert.That(existedAfterRegistration, Is.False);
            Assert.That(loggerProvider, Is.TypeOf<FileLoggerProvider>());
            Assert.That(File.ReadAllText(logPath), Does.Contain("Information Cat[0] hello"));
        }
    }

    [Test]
    public void AddDesktopKitFileLogger_WorksWithLoggerFactory() {
        ServiceCollection services = new();
        services.AddLogging(logging => logging.AddDesktopKitFileLogger(logPath, options => options.MinimumLevel = LogLevel.Warning));
        using ServiceProvider provider = services.BuildServiceProvider();
        ILoggerFactory factory = provider.GetRequiredService<ILoggerFactory>();

        ILogger logger = factory.CreateLogger("Cat");
        logger.Log(LogLevel.Information, default, "skipped", null, (state, _) => state);
        logger.Log(LogLevel.Warning, default, "kept", null, (state, _) => state);

        string text = File.ReadAllText(logPath);
        using (Assert.EnterMultipleScope()) {
            Assert.That(text, Does.Contain("kept"));
            Assert.That(text, Does.Not.Contain("skipped"));
        }
    }

    [Test]
    public void AddDesktopKitFileLogger_CalledTwice_RegistersOneProviderAndSecondConfigureIsIgnored() {
        ServiceCollection services = new();
        TestLoggingBuilder builder = new(services);

        builder.AddDesktopKitFileLogger(logPath, options => options.RetainedFileCount = 2);
        builder.AddDesktopKitFileLogger(Path.Combine(workDirectory, "other.log"), options => options.MinimumLevel = LogLevel.Critical);
        using ServiceProvider provider = services.BuildServiceProvider();

        ILoggerProvider loggerProvider = provider.GetServices<ILoggerProvider>().Single();
        loggerProvider.CreateLogger("Cat").Log(LogLevel.Information, default, "hello", null, (state, _) => state);
        using (Assert.EnterMultipleScope()) {
            Assert.That(provider.GetServices<ILoggerProvider>().OfType<FileLoggerProvider>().Count(), Is.EqualTo(1));
            Assert.That(File.Exists(logPath), Is.True);
            Assert.That(File.Exists(Path.Combine(workDirectory, "other.log")), Is.False);
        }
    }

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("relative.log")]
    public void AddDesktopKitFileLogger_FilePathInvalid_ThrowsArgumentException(string filePath) {
        TestLoggingBuilder builder = new(new ServiceCollection());

        Assert.Throws<ArgumentException>(() => builder.AddDesktopKitFileLogger(filePath));
        Assert.That(Directory.Exists(workDirectory), Is.False);
    }

    [TestCase(0L)]
    [TestCase(-5L)]
    public void AddDesktopKitFileLogger_MaxFileBytesNotPositive_ThrowsArgumentOutOfRangeException(long maxFileBytes) {
        TestLoggingBuilder builder = new(new ServiceCollection());

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.AddDesktopKitFileLogger(logPath, options => options.MaxFileBytes = maxFileBytes));
        Assert.That(Directory.Exists(workDirectory), Is.False);
    }

    [Test]
    public void AddDesktopKitFileLogger_NegativeRetainedFileCount_ThrowsArgumentOutOfRangeException() {
        TestLoggingBuilder builder = new(new ServiceCollection());

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.AddDesktopKitFileLogger(logPath, options => options.RetainedFileCount = -1));
        Assert.That(Directory.Exists(workDirectory), Is.False);
    }

    [Test]
    public void AddDesktopKitFileLogger_NullEncoding_ThrowsArgumentNullException() {
        TestLoggingBuilder builder = new(new ServiceCollection());

        Assert.Throws<ArgumentNullException>(() => builder.AddDesktopKitFileLogger(logPath, options => options.Encoding = null!));
        Assert.That(Directory.Exists(workDirectory), Is.False);
    }

    [Test]
    public void AddDesktopKitFileLogger_NullBuilder_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => FileLoggerBuilderExtensions.AddDesktopKitFileLogger(null!, logPath));
    }

    private sealed class TestLoggingBuilder : ILoggingBuilder {
        public TestLoggingBuilder(IServiceCollection services) {
            Services = services;
        }

        public IServiceCollection Services { get; }
    }
}
