using System.Globalization;
using System.IO;
using System.Text.Json;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Recovery;

[TestFixture]
internal sealed class RenderFailureRestartHistoryTests {
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    // 既有檔案格式的基準範本，不隨成員名稱或混淆改變。
    private const string FormatTemplate = """
        {
          "restartsUtc": [
            "2026-12-17T10:20:00.0000000\u002B00:00",
            "2026-12-17T10:30:15.1230000\u002B00:00"
          ]
        }
        """;

    private string root = null!;
    private ListLogger<RenderFailureRestartHistory> logger = null!;

    [SetUp]
    public void SetUp() {
        root = Path.Combine(Path.GetTempPath(), "DesktopKitRenderFailureHistory-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        logger = new ListLogger<RenderFailureRestartHistory>();
    }

    [TearDown]
    public void TearDown() {
        if (Directory.Exists(root)) {
            Directory.Delete(root, recursive: true);
        }
    }

    [Test]
    public void LoadRecent_FileMissing_ReturnsEmptyWithoutLogging() {
        RenderFailureRestartHistory sut = CreateSut();

        IReadOnlyList<DateTimeOffset> result = sut.LoadRecent(Now, Window);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Empty);
            Assert.That(logger.Entries, Is.Empty);
        }
    }

    [Test]
    public void Save_ThenLoadRecent_ReturnsSavedTimestamp() {
        RenderFailureRestartHistory sut = CreateSut();

        bool saved = sut.Save([], Now);
        IReadOnlyList<DateTimeOffset> result = sut.LoadRecent(Now, Window);

        using (Assert.EnterMultipleScope()) {
            Assert.That(saved, Is.True);
            Assert.That(result, Is.EqualTo(new[] { Now }));
        }
    }

    [Test]
    public void Save_WithExistingRecent_AppendsNowAfterExistingEntries() {
        RenderFailureRestartHistory sut = CreateSut();
        DateTimeOffset first = Now.AddMinutes(-5);
        DateTimeOffset second = Now.AddMinutes(-2);

        sut.Save([first, second], Now);
        IReadOnlyList<DateTimeOffset> result = sut.LoadRecent(Now, Window);

        Assert.That(result, Is.EqualTo(new[] { first, second, Now }));
    }

    [Test]
    public void Save_WritesJsonWithRestartsUtcArrayInRoundtripFormat() {
        RenderFailureRestartHistory sut = CreateSut();

        sut.Save([], new DateTimeOffset(2026, 12, 17, 18, 10, 0, TimeSpan.FromHours(8)));

        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(HistoryPath));
        string?[] values = [.. document.RootElement.GetProperty("restartsUtc").EnumerateArray().Select(item => item.GetString())];
        Assert.That(values, Is.EqualTo(new[] { "2026-12-17T10:10:00.0000000+00:00" }));
    }

    [Test]
    public void LoadRecent_EntriesOlderThanWindow_AreExcludedIncludingExactBoundary() {
        WriteHistory(
            Now - Window,
            Now - Window - TimeSpan.FromSeconds(1),
            Now - Window + TimeSpan.FromSeconds(1),
            Now.AddMinutes(-1)
        );
        RenderFailureRestartHistory sut = CreateSut();

        IReadOnlyList<DateTimeOffset> result = sut.LoadRecent(Now, Window);

        Assert.That(result, Is.EqualTo(new[] { Now - Window + TimeSpan.FromSeconds(1), Now.AddMinutes(-1) }));
    }

    [Test]
    public void LoadRecent_EntriesLaterThanNow_AreDiscarded() {
        WriteHistory(Now.AddSeconds(1), Now.AddHours(1), Now);
        RenderFailureRestartHistory sut = CreateSut();

        IReadOnlyList<DateTimeOffset> result = sut.LoadRecent(Now, Window);

        Assert.That(result, Is.EqualTo(new[] { Now }));
    }

    [Test]
    public void LoadRecent_UnparsableEntries_AreSkipped() {
        File.WriteAllText(HistoryPath, "{\"restartsUtc\":[\"not a time\",\"2026-12-17T09:58:00.0000000+00:00\",null,\"\"]}");
        RenderFailureRestartHistory sut = CreateSut();

        IReadOnlyList<DateTimeOffset> result = sut.LoadRecent(Now, Window);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(new[] { new DateTimeOffset(2026, 12, 17, 9, 58, 0, TimeSpan.Zero) }));
            Assert.That(logger.Entries, Is.Empty);
        }
    }

    [TestCase("not json")]
    [TestCase("[1,2,3]")]
    [TestCase("{\"restartsUtc\":\"x\"}")]
    [TestCase("")]
    public void LoadRecent_CorruptFile_ReturnsEmptyAndLogsWarning(string content) {
        File.WriteAllText(HistoryPath, content);
        RenderFailureRestartHistory sut = CreateSut();

        IReadOnlyList<DateTimeOffset> result = sut.LoadRecent(Now, Window);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Empty);
            Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4906 }));
        }
    }

    [Test]
    public void LoadRecent_JsonWithoutRestartsProperty_ReturnsEmptyWithoutLogging() {
        File.WriteAllText(HistoryPath, "{}");
        RenderFailureRestartHistory sut = CreateSut();

        IReadOnlyList<DateTimeOffset> result = sut.LoadRecent(Now, Window);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Empty);
            Assert.That(logger.Entries, Is.Empty);
        }
    }

    [Test]
    public void Save_RootIsAFile_ReturnsFalseAndLogsWarningWithoutThrowing() {
        string blocker = Path.Combine(root, "blocker");
        File.WriteAllText(blocker, "x");
        RenderFailureRestartHistory sut = new(new AtomicFileStore(blocker), logger);

        bool saved = false;
        Assert.DoesNotThrow(() => saved = sut.Save([], Now));

        using (Assert.EnterMultipleScope()) {
            Assert.That(saved, Is.False);
            Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4907 }));
        }
    }

    [Test]
    public void Constructor_NullArguments_ThrowsArgumentNullException() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => _ = new RenderFailureRestartHistory(null!, logger));
            Assert.Throws<ArgumentNullException>(() => _ = new RenderFailureRestartHistory(new AtomicFileStore(root), null!));
        }
    }

    private string HistoryPath => Path.Combine(root, RenderFailureRestartHistory.FileName);

    [Test]
    public void Save_FixedTimestamps_MatchesFixedFormatTemplate() {
        RenderFailureRestartHistory sut = CreateSut();

        sut.Save([new DateTimeOffset(2026, 12, 17, 10, 20, 0, TimeSpan.Zero)], new DateTimeOffset(2026, 12, 17, 10, 30, 15, 123, TimeSpan.Zero));

        string content = File.ReadAllText(HistoryPath).Replace("\r\n", "\n");
        Assert.That(content, Is.EqualTo(FormatTemplate));
    }

    [Test]
    public void LoadRecent_FixedFormatTemplate_ReturnsSameTimestamps() {
        File.WriteAllText(HistoryPath, FormatTemplate);
        RenderFailureRestartHistory sut = CreateSut();

        IReadOnlyList<DateTimeOffset> result = sut.LoadRecent(new DateTimeOffset(2026, 12, 17, 10, 30, 15, 123, TimeSpan.Zero), TimeSpan.FromMinutes(30));

        using (Assert.EnterMultipleScope()) {
            Assert.That(
                result,
                Is.EqualTo(new[] {
                    new DateTimeOffset(2026, 12, 17, 10, 20, 0, TimeSpan.Zero),
                    new DateTimeOffset(2026, 12, 17, 10, 30, 15, 123, TimeSpan.Zero)
                })
            );
            Assert.That(logger.Entries, Is.Empty);
        }
    }

    private RenderFailureRestartHistory CreateSut() {
        return new RenderFailureRestartHistory(new AtomicFileStore(root), logger);
    }

    private void WriteHistory(params DateTimeOffset[] timestamps) {
        string items = string.Join(",", timestamps.Select(timestamp => $"\"{timestamp.ToString("O", CultureInfo.InvariantCulture)}\""));
        File.WriteAllText(HistoryPath, $"{{\"restartsUtc\":[{items}]}}");
    }
}
