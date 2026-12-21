using System.IO;
using System.Text.Json;
using CloudyWing.DesktopKit.Hosting.Tests.Flow;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing;

[TestFixture]
internal sealed class StartupMarkerWriterTests {
    private const string FormatTemplate = """{"schema":"desktopkit.startup-marker.v1","processId":__PROCESS_ID__,"rootComponent":"__ROOT_COMPONENT__","writtenAtUtc":"2026-12-17T10:30:15.1230000Z"}""";

    private string directory = null!;
    private string markerPath = null!;
    private ListLogger<StartupMarkerWriter> logger = null!;
    private CountingTimeProvider timeProvider = null!;

    [SetUp]
    public void SetUp() {
        directory = HostTestHelpers.CreateTemporaryDirectory();
        markerPath = Path.Combine(directory, "marker.json");
        logger = new ListLogger<StartupMarkerWriter>();
        timeProvider = new CountingTimeProvider();
    }

    [TearDown]
    public void TearDown() {
        if (Directory.Exists(directory)) {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void TryWrite_Enabled_WritesSchemaProcessIdAndRootComponent() {
        StartupMarkerWriter sut = CreateSut();

        sut.TryWrite(typeof(TestRootComponent));

        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(markerPath));
        JsonElement root = document.RootElement;
        using (Assert.EnterMultipleScope()) {
            Assert.That(root.GetProperty("schema").GetString(), Is.EqualTo("desktopkit.startup-marker.v1"));
            Assert.That(root.GetProperty("processId").GetInt32(), Is.EqualTo(Environment.ProcessId));
            Assert.That(root.GetProperty("rootComponent").GetString(), Is.EqualTo(typeof(TestRootComponent).FullName));
            Assert.That(DateTimeOffset.TryParse(root.GetProperty("writtenAtUtc").GetString(), out _), Is.True);
        }
    }

    [Test]
    public void TryWrite_CalledTwice_WritesOnce() {
        StartupMarkerWriter sut = CreateSut();

        sut.TryWrite(typeof(TestRootComponent));
        sut.TryWrite(typeof(TestRootComponent));

        Assert.That(timeProvider.CallCount, Is.EqualTo(1));
    }

    [Test]
    public void TryWrite_ConcurrentCalls_WritesOnce() {
        StartupMarkerWriter sut = CreateSut();
        using Barrier barrier = new(16);

        Task[] tasks = Enumerable.Range(0, 16).Select(_ => Task.Run(() => {
            barrier.SignalAndWait();
            sut.TryWrite(typeof(TestRootComponent));
        })).ToArray();
        Task.WaitAll(tasks);

        using (Assert.EnterMultipleScope()) {
            Assert.That(timeProvider.CallCount, Is.EqualTo(1));
            Assert.That(Directory.GetFiles(directory), Is.EqualTo(new[] { markerPath }));
        }
    }

    [Test]
    public void TryWrite_TargetExists_Overwrites() {
        File.WriteAllText(markerPath, "old");
        StartupMarkerWriter sut = CreateSut();

        sut.TryWrite(typeof(TestRootComponent));

        Assert.That(File.ReadAllText(markerPath), Does.Contain("desktopkit.startup-marker.v1"));
    }

    [Test]
    public void TryWrite_DirectoryMissing_DoesNotThrowAndLogsWarning() {
        string missing = Path.Combine(directory, "missing", "marker.json");
        StartupMarkerWriter sut = new(missing, logger, timeProvider);

        Assert.DoesNotThrow(() => sut.TryWrite(typeof(TestRootComponent)));

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
            Assert.That(File.Exists(missing), Is.False);
        }
    }

    [Test]
    public void TryWrite_Always_LeavesNoTemporaryFile() {
        StartupMarkerWriter sut = CreateSut();

        sut.TryWrite(typeof(TestRootComponent));

        Assert.That(Directory.GetFiles(directory), Is.EqualTo(new[] { markerPath }));
    }

    [Test]
    public void TryWrite_FixedTime_MatchesFixedFormatTemplate() {
        StartupMarkerWriter sut = new(markerPath, logger, new FixedTimeProvider());

        sut.TryWrite(typeof(TestRootComponent));

        string content = File.ReadAllText(markerPath);
        Assert.That(content, Is.EqualTo(CreateTemplate()));
    }

    // 既有檔案格式的基準範本（單行、camelCase 鍵名），不隨成員名稱或混淆改變；processId 與型別名稱隨執行環境代入。
    private static string CreateTemplate() {
        return FormatTemplate
            .Replace("__PROCESS_ID__", Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("__ROOT_COMPONENT__", typeof(TestRootComponent).FullName, StringComparison.Ordinal);
    }

    private StartupMarkerWriter CreateSut() {
        return new StartupMarkerWriter(markerPath, logger, timeProvider);
    }

    internal sealed class FixedTimeProvider : TimeProvider {
        public override DateTimeOffset GetUtcNow() {
            return new DateTimeOffset(2026, 12, 17, 10, 30, 15, 123, TimeSpan.Zero);
        }
    }

    internal sealed class CountingTimeProvider : TimeProvider {
        private int callCount;

        public int CallCount => Volatile.Read(ref callCount);

        public override DateTimeOffset GetUtcNow() {
            Interlocked.Increment(ref callCount);
            return base.GetUtcNow();
        }
    }
}
