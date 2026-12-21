using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class ForwardingLoggerTests {
    [Test]
    public void Log_TargetNotSet_DoesNotThrow() {
        ForwardingLogger sut = new();

        Assert.DoesNotThrow(() => Write(sut, LogLevel.Error, new InvalidOperationException("x")));
    }

    [Test]
    public void IsEnabled_TargetNotSet_ReturnsFalse() {
        ForwardingLogger sut = new();

        Assert.That(sut.IsEnabled(LogLevel.Critical), Is.False);
    }

    [Test]
    public void Log_TargetSet_ForwardsEntryToTarget() {
        ListLogger<ForwardingLoggerTests> target = new();
        ForwardingLogger sut = new() { Target = target };

        Write(sut, LogLevel.Warning);

        Assert.That(target.Entries, Has.Count.EqualTo(1));
    }

    [Test]
    public void Log_TargetReplacedAfterLoggerWasHandedOut_ForwardsToLatestTarget() {
        ListLogger<ForwardingLoggerTests> first = new();
        ListLogger<ForwardingLoggerTests> second = new();
        ForwardingLogger sut = new() { Target = first };
        ILogger handedOut = sut;

        sut.Target = second;
        Write(handedOut, LogLevel.Error);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first.Entries, Is.Empty);
            Assert.That(second.Entries, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void Target_SetNull_ThrowsArgumentNullException() {
        ForwardingLogger sut = new();

        Assert.Throws<ArgumentNullException>(() => sut.Target = null!);
    }

    private static void Write(ILogger logger, LogLevel level, Exception? exception = null) {
        logger.Log(level, new EventId(1), "訊息", exception, (state, _) => state);
    }
}
