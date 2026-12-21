using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
public sealed class ExternalLinkPolicyTests {
    [TestCase("https://example.com/a")]
    [TestCase("http://example.com/a")]
    [TestCase("HTTPS://EXAMPLE.COM")]
    public void Decide_WebUrlInDefaultBrowserMode_ReturnsOpenExternally(string url) {
        LinkDecision result = ExternalLinkPolicy.Decide(new Uri(url), false, ExternalLinkMode.OpenInDefaultBrowser);

        Assert.That(result, Is.EqualTo(LinkDecision.OpenExternally));
    }

    [TestCase("mailto:a@b.c")]
    [TestCase("file:///c:/x.txt")]
    [TestCase("ms-settings:display")]
    [TestCase("ftp://example.com/a")]
    public void Decide_NonWebUrlInDefaultBrowserMode_ReturnsCancelLoad(string url) {
        LinkDecision result = ExternalLinkPolicy.Decide(new Uri(url), false, ExternalLinkMode.OpenInDefaultBrowser);

        Assert.That(result, Is.EqualTo(LinkDecision.CancelLoad));
    }

    [Test]
    public void Decide_RelativeUrlInDefaultBrowserMode_ReturnsCancelLoad() {
        LinkDecision result = ExternalLinkPolicy.Decide(new Uri("/x", UriKind.Relative), false, ExternalLinkMode.OpenInDefaultBrowser);

        Assert.That(result, Is.EqualTo(LinkDecision.CancelLoad));
    }

    [TestCase(ExternalLinkMode.OpenInDefaultBrowser)]
    [TestCase(ExternalLinkMode.Cancel)]
    [TestCase(ExternalLinkMode.OpenInWebView)]
    public void Decide_AppOrigin_ReturnsOpenInWebViewForAnyMode(ExternalLinkMode mode) {
        LinkDecision result = ExternalLinkPolicy.Decide(new Uri("https://app.invalid/page"), true, mode);

        Assert.That(result, Is.EqualTo(LinkDecision.OpenInWebView));
    }

    [Test]
    public void Decide_HttpsUrlInCancelMode_ReturnsCancelLoad() {
        LinkDecision result = ExternalLinkPolicy.Decide(new Uri("https://example.com/a"), false, ExternalLinkMode.Cancel);

        Assert.That(result, Is.EqualTo(LinkDecision.CancelLoad));
    }

    [Test]
    public void Decide_HttpsUrlInOpenInWebViewMode_ReturnsOpenInWebView() {
        LinkDecision result = ExternalLinkPolicy.Decide(new Uri("https://example.com/a"), false, ExternalLinkMode.OpenInWebView);

        Assert.That(result, Is.EqualTo(LinkDecision.OpenInWebView));
    }

    [Test]
    public void Decide_UndefinedMode_ReturnsCancelLoad() {
        LinkDecision result = ExternalLinkPolicy.Decide(new Uri("https://example.com/a"), false, (ExternalLinkMode)99);

        Assert.That(result, Is.EqualTo(LinkDecision.CancelLoad));
    }

    [Test]
    public void Decide_NullUrl_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => ExternalLinkPolicy.Decide(null!, false, ExternalLinkMode.Cancel));
    }
}
