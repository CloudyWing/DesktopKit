using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Web.WebView2.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewRecoverySourcesTests {
    private List<(string Reason, bool IsCheckRequired)> received = null!;

    [SetUp]
    public void SetUp() {
        received = [];
    }

    [Test]
    public void OnDisplaySettingsChanged_Raised_TriggersWithCheckRequired() {
        using WebViewRecoverySources sut = CreateSut(RecoveryTriggers.None);

        sut.OnDisplaySettingsChanged(null, EventArgs.Empty);

        Assert.That(received, Is.EqualTo(new[] { (nameof(RecoveryTriggers.DisplaySettingsChanged), true) }));
    }

    [Test]
    public void HandleProcessFailed_EnabledKind_TriggersWithoutCheck() {
        using WebViewRecoverySources sut = CreateSut(RecoveryTriggers.BrowserProcessExited);

        sut.HandleProcessFailed(CoreWebView2ProcessFailedKind.BrowserProcessExited);

        Assert.That(received.Select(item => item.IsCheckRequired), Is.EqualTo(new[] { false }));
    }

    private WebViewRecoverySources CreateSut(RecoveryTriggers triggers) {
        return new WebViewRecoverySources(
            triggers,
            (reason, isCheckRequired) => received.Add((reason, isCheckRequired)),
            NullLogger.Instance
        );
    }
}
