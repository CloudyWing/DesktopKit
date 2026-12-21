using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class RecoveryTriggerMapTests {
    [TestCase(SessionSwitchReason.SessionUnlock, RecoveryTriggers.SessionUnlock)]
    [TestCase(SessionSwitchReason.RemoteConnect, RecoveryTriggers.SessionRemoteConnect)]
    [TestCase(SessionSwitchReason.ConsoleConnect, RecoveryTriggers.SessionConsoleConnect)]
    [TestCase(SessionSwitchReason.SessionLock, RecoveryTriggers.None)]
    [TestCase(SessionSwitchReason.SessionLogon, RecoveryTriggers.None)]
    [TestCase(SessionSwitchReason.RemoteDisconnect, RecoveryTriggers.None)]
    public void FromSessionSwitch_Reason_ReturnsExpectedFlag(SessionSwitchReason reason, RecoveryTriggers expected) {
        Assert.That(RecoveryTriggerMap.FromSessionSwitch(reason), Is.EqualTo(expected));
    }

    [TestCase(PowerModes.Resume, RecoveryTriggers.PowerResume)]
    [TestCase(PowerModes.Suspend, RecoveryTriggers.None)]
    [TestCase(PowerModes.StatusChange, RecoveryTriggers.None)]
    public void FromPowerMode_Mode_ReturnsExpectedFlag(PowerModes mode, RecoveryTriggers expected) {
        Assert.That(RecoveryTriggerMap.FromPowerMode(mode), Is.EqualTo(expected));
    }

    [TestCase(CoreWebView2ProcessFailedKind.RenderProcessExited, RecoveryTriggers.RenderProcessFailed)]
    [TestCase(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive, RecoveryTriggers.RenderProcessFailed)]
    [TestCase(CoreWebView2ProcessFailedKind.BrowserProcessExited, RecoveryTriggers.BrowserProcessExited)]
    [TestCase(CoreWebView2ProcessFailedKind.GpuProcessExited, RecoveryTriggers.None)]
    [TestCase(CoreWebView2ProcessFailedKind.UnknownProcessExited, RecoveryTriggers.None)]
    [TestCase(CoreWebView2ProcessFailedKind.UtilityProcessExited, RecoveryTriggers.None)]
    public void FromProcessFailed_Kind_ReturnsExpectedFlag(CoreWebView2ProcessFailedKind kind, RecoveryTriggers expected) {
        Assert.That(RecoveryTriggerMap.FromProcessFailed(kind), Is.EqualTo(expected));
    }

    [Test]
    public void Default_Triggers_DoNotContainRemoteAndConsoleConnect() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(RecoveryTriggers.Default.HasFlag(RecoveryTriggers.SessionRemoteConnect), Is.False);
            Assert.That(RecoveryTriggers.Default.HasFlag(RecoveryTriggers.SessionConsoleConnect), Is.False);
            Assert.That(RecoveryTriggers.Default.HasFlag(RecoveryTriggers.SessionUnlock), Is.True);
            Assert.That(RecoveryTriggers.Default.HasFlag(RecoveryTriggers.PowerResume), Is.True);
            Assert.That(RecoveryTriggers.Default.HasFlag(RecoveryTriggers.DisplaySettingsChanged), Is.True);
            Assert.That(RecoveryTriggers.Default.HasFlag(RecoveryTriggers.RenderProcessFailed), Is.True);
            Assert.That(RecoveryTriggers.Default.HasFlag(RecoveryTriggers.BrowserProcessExited), Is.True);
            Assert.That(RecoveryTriggers.Default.HasFlag(RecoveryTriggers.GraphicsException), Is.True);
            Assert.That(new WebViewRecoveryOptions().Triggers, Is.EqualTo(RecoveryTriggers.Default));
        }
    }

    [Test]
    public void SkipsDebounce_WindowRestoredFromHidden_ReturnsTrue() {
        Assert.That(RecoveryTriggerMap.SkipsDebounce(RecoveryTriggers.WindowRestoredFromHidden), Is.True);
    }

    [TestCase(RecoveryTriggers.None)]
    [TestCase(RecoveryTriggers.SessionUnlock)]
    [TestCase(RecoveryTriggers.PowerResume)]
    [TestCase(RecoveryTriggers.DisplaySettingsChanged)]
    [TestCase(RecoveryTriggers.RenderProcessFailed)]
    [TestCase(RecoveryTriggers.BrowserProcessExited)]
    [TestCase(RecoveryTriggers.GraphicsException)]
    [TestCase(RecoveryTriggers.SessionRemoteConnect)]
    [TestCase(RecoveryTriggers.SessionConsoleConnect)]
    [TestCase(RecoveryTriggers.Default)]
    public void SkipsDebounce_OtherFlags_ReturnsFalse(RecoveryTriggers flag) {
        Assert.That(RecoveryTriggerMap.SkipsDebounce(flag), Is.False);
    }

    [Test]
    public void IsEnabled_FlagInConfigured_ReturnsTrue() {
        Assert.That(
            RecoveryTriggerMap.IsEnabled(RecoveryTriggers.PowerResume | RecoveryTriggers.SessionUnlock, RecoveryTriggers.PowerResume),
            Is.True
        );
    }

    [Test]
    public void IsEnabled_FlagNotInConfigured_ReturnsFalse() {
        Assert.That(
            RecoveryTriggerMap.IsEnabled(RecoveryTriggers.PowerResume, RecoveryTriggers.SessionUnlock),
            Is.False
        );
    }

    [Test]
    public void IsEnabled_NoneFlag_ReturnsFalse() {
        Assert.That(RecoveryTriggerMap.IsEnabled(RecoveryTriggers.Default, RecoveryTriggers.None), Is.False);
    }

    [Test]
    public void IsEnabled_NoneConfigured_ReturnsFalseForAnyFlag() {
        Assert.That(RecoveryTriggerMap.IsEnabled(RecoveryTriggers.None, RecoveryTriggers.GraphicsException), Is.False);
    }
}
