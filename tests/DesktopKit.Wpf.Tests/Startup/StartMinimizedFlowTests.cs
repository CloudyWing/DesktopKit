using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Startup;

[TestFixture]
public sealed class StartMinimizedFlowTests {
    private FakeSurface surface = null!;
    private ListLogger<StartMinimizedFlowTests> logger = null!;

    [SetUp]
    public void SetUp() {
        surface = new FakeSurface();
        logger = new ListLogger<StartMinimizedFlowTests>();
    }

    [Test]
    public void Present_NotRequested_ShowsAndReturnsShown() {
        int trayCalls = 0;
        StartMinimizedFlow sut = new(surface, () => {
            trayCalls++;
            return true;
        }, logger);

        StartupPresentation result = sut.Present(false);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(StartupPresentation.Shown));
            Assert.That(surface.Calls, Is.EqualTo(new[] { "Show" }));
            Assert.That(trayCalls, Is.EqualTo(0));
        }
    }

    [Test]
    public void Present_RequestedAndTrayShown_DoesNotShowWindowAndReturnsHiddenToTray() {
        StartMinimizedFlow sut = new(surface, () => true, logger);

        StartupPresentation result = sut.Present(true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(StartupPresentation.HiddenToTray));
            Assert.That(surface.Calls, Is.Empty);
            Assert.That(logger.Of(LogLevel.Information).Any(entry => entry.EventId.Id == 4851), Is.True);
        }
    }

    [Test]
    public void Present_RequestedAndNoTray_ShowsMinimizedAndReturnsMinimized() {
        StartMinimizedFlow sut = new(surface, null, logger);

        StartupPresentation result = sut.Present(true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(StartupPresentation.Minimized));
            Assert.That(surface.Calls, Is.EqualTo(new[] { "ShowMinimized" }));
        }
    }

    [Test]
    public void Present_RequestedAndTrayFails_ShowsMinimizedAndLogsEvent4852() {
        StartMinimizedFlow sut = new(surface, () => false, logger);

        StartupPresentation result = sut.Present(true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.EqualTo(StartupPresentation.Minimized));
            Assert.That(surface.Calls, Is.EqualTo(new[] { "ShowMinimized" }));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4852), Is.EqualTo(1));
        }
    }

    [Test]
    public void Present_RequestedAndTrayShown_NeverCallsShowOrShowMinimized() {
        StartMinimizedFlow sut = new(surface, () => true, logger);

        sut.Present(true);

        Assert.That(surface.Calls, Is.Empty);
    }

    [Test]
    public void Present_RequestedAndTrayFails_AlwaysEndsWithShowMinimized() {
        StartMinimizedFlow sut = new(surface, () => false, logger);

        sut.Present(true);

        Assert.That(surface.Calls.Last(), Is.EqualTo("ShowMinimized"));
    }

    private sealed class FakeSurface : IStartupWindowSurface {
        public List<string> Calls { get; } = [];

        public void Show() {
            Calls.Add("Show");
        }

        public void ShowMinimized() {
            Calls.Add("ShowMinimized");
        }
    }
}
