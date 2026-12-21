using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class RecoveryTriggersFlagTests {
    [Test]
    public void WindowRestoredFromHidden_Value_Is256AndDoesNotOverlapExistingFlags() {
        RecoveryTriggers[] existing = [
            RecoveryTriggers.SessionUnlock,
            RecoveryTriggers.PowerResume,
            RecoveryTriggers.DisplaySettingsChanged,
            RecoveryTriggers.RenderProcessFailed,
            RecoveryTriggers.BrowserProcessExited,
            RecoveryTriggers.GraphicsException,
            RecoveryTriggers.SessionRemoteConnect,
            RecoveryTriggers.SessionConsoleConnect
        ];

        using (Assert.EnterMultipleScope()) {
            Assert.That((int)RecoveryTriggers.WindowRestoredFromHidden, Is.EqualTo(256));
            Assert.That(existing.All(flag => (flag & RecoveryTriggers.WindowRestoredFromHidden) == RecoveryTriggers.None), Is.True);
        }
    }

    [Test]
    public void Default_DoesNotContainWindowRestoredFromHidden() {
        Assert.That(RecoveryTriggers.Default.HasFlag(RecoveryTriggers.WindowRestoredFromHidden), Is.False);
    }

    [TestCase(RecoveryTriggers.Default, false)]
    [TestCase(RecoveryTriggers.WindowRestoredFromHidden, true)]
    [TestCase(RecoveryTriggers.Default | RecoveryTriggers.WindowRestoredFromHidden, true)]
    [TestCase(RecoveryTriggers.None, false)]
    public void IsEnabled_WindowRestoredFromHidden_ReflectsConfiguration(RecoveryTriggers configured, bool expected) {
        Assert.That(RecoveryTriggerMap.IsEnabled(configured, RecoveryTriggers.WindowRestoredFromHidden), Is.EqualTo(expected));
    }
}
