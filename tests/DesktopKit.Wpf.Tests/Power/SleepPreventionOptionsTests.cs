using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Power;

[TestFixture]
public sealed class SleepPreventionOptionsTests {
    [Test]
    public void Defaults_KeepDisplayOnFalseAndKeysEmpty() {
        SleepPreventionOptions options = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(options.KeepDisplayOn, Is.False);
            Assert.That(options.Keys, Is.Empty);
        }
    }
}
