using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class DeferredLoggerTests {
    [Test]
    public void Log_BeforeConnect_DoesNotThrow() {
        DeferredLogger<DeferredLoggerTests> sut = new();

        Assert.DoesNotThrow(() => Write(sut, LogLevel.Error, "早期訊息"));
    }

    [Test]
    public void Connect_EntriesWrittenBefore_ReplaysThemInOrderToTarget() {
        ListLogger<DeferredLoggerTests> target = new();
        DeferredLogger<DeferredLoggerTests> sut = new();
        Write(sut, LogLevel.Warning, "第一筆");
        Write(sut, LogLevel.Error, "第二筆");

        sut.Connect(target);

        using (Assert.EnterMultipleScope()) {
            Assert.That(target.Entries.Select(entry => entry.Message), Is.EqualTo(new[] { "第一筆", "第二筆" }));
            Assert.That(target.Entries.Select(entry => entry.Level), Is.EqualTo(new[] { LogLevel.Warning, LogLevel.Error }));
        }
    }

    [Test]
    public void Log_AfterConnect_ForwardsDirectlyAndDoesNotReplayAgain() {
        ListLogger<DeferredLoggerTests> target = new();
        DeferredLogger<DeferredLoggerTests> sut = new();
        Write(sut, LogLevel.Warning, "早期訊息");
        sut.Connect(target);

        Write(sut, LogLevel.Error, "後續訊息");

        Assert.That(target.Entries.Select(entry => entry.Message), Is.EqualTo(new[] { "早期訊息", "後續訊息" }));
    }

    [Test]
    public void Log_MoreThanLimitBeforeConnect_KeepsOnlyFirstEntries() {
        ListLogger<DeferredLoggerTests> target = new();
        DeferredLogger<DeferredLoggerTests> sut = new();
        for (int index = 0; index < DeferredLogger<DeferredLoggerTests>.MaxPendingEntries + 5; index++) {
            Write(sut, LogLevel.Warning, $"訊息 {index}");
        }

        sut.Connect(target);

        Assert.That(target.Entries, Has.Count.EqualTo(DeferredLogger<DeferredLoggerTests>.MaxPendingEntries));
    }

    [Test]
    public void Connect_Null_ThrowsArgumentNullException() {
        DeferredLogger<DeferredLoggerTests> sut = new();

        Assert.Throws<ArgumentNullException>(() => sut.Connect(null!));
    }

    private static void Write(ILogger logger, LogLevel level, string message) {
        logger.Log(level, new EventId(1), message, null, (state, _) => state);
    }
}
