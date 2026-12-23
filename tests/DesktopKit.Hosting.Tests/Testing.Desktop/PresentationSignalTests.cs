using System.Text;
using CloudyWing.DesktopKit.Testing.Desktop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing.Desktop;

[TestFixture]
internal sealed class PresentationSignalTests {
    [Test]
    public void Parse_UnknownFields_AreIgnored() {
        PresentationSignal result = Parse(
            """{"schema":"desktopkit.presentation.v1","processId":1,"state":"minimized","windowHandle":42,"future":{"a":1}}"""
        );

        Assert.That(result, Is.EqualTo(new PresentationSignal(DesktopWindowState.Minimized, 42, false)));
    }

    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHandle":1}""", false)]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHandle":1,"handleCreatedAfterPresentation":true}""", true)]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHandle":1,"handleCreatedAfterPresentation":false}""", false)]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHandle":1,"handleCreatedAfterPresentation":"true"}""", false)]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHandle":1,"handleCreatedAfterPresentation":1}""", false)]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden","windowHandle":1,"handleCreatedAfterPresentation":null}""", false)]
    public void Parse_HandleCreatedAfterPresentation_IsTrueOnlyForJsonTrue(string content, bool expected) {
        PresentationSignal result = Parse(content);

        Assert.That(result.IsHandleCreatedAfterPresentation, Is.EqualTo(expected));
    }

    [TestCase("ready")]
    [TestCase("""{"schema":"other","state":"hidden","windowHandle":0}""")]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"other","windowHandle":0}""")]
    [TestCase("""{"schema":"desktopkit.presentation.v1","state":"hidden"}""")]
    public void Parse_InvalidContent_ThrowsInvalidOperationException(string content) {
        Assert.Throws<InvalidOperationException>(() => Parse(content));
    }

    private static PresentationSignal Parse(string content) {
        return PresentationSignal.Parse(Encoding.UTF8.GetBytes(content));
    }
}
