using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class DesktopAppPresentationSignalFlowTests {
    private FakeDesktopAppRuntime fake = null!;
    private DesktopAppOptions options = null!;
    private DesktopApp app = null!;

    [SetUp]
    public void SetUp() {
        fake = new FakeDesktopAppRuntime();
        options = new DesktopAppOptions { AppId = "Test.App", RootComponentType = typeof(TestRootComponent) };
        options.OnStarted = _ => {
            fake.Record(DesktopAppStep.Started);
            return Task.CompletedTask;
        };
        app = new DesktopApp(options, fake);
        EnableStartupMarker(true);
    }

    [Test]
    public async Task RunStartup_MarkerEnabled_WritesSignalAfterActivationAndBeforeStartedAsync() {
        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.PresentationSignals, Has.Count.EqualTo(1));
        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.PresentationSignals[0], Does.Contain(DesktopAppStep.InitialPresentation));
            Assert.That(fake.PresentationSignals[0], Does.Contain(DesktopAppStep.Activation));
            Assert.That(fake.PresentationSignals[0], Does.Not.Contain(DesktopAppStep.Started));
        }
    }

    [Test]
    public async Task RunStartup_MarkerDisabled_DoesNotWriteSignalAsync() {
        EnableStartupMarker(false);

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.PresentationSignals, Is.Empty);
    }

    [Test]
    public async Task RunStartup_InitialPresentationDisabled_WritesSignalAsync() {
        options.InitialPresentation.IsEnabled = false;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.PresentationSignals, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task RunStartup_InitialPresentationReplaced_WritesSignalAfterReplacementAsync() {
        int? signalsDuringReplacement = null;
        options.InitialPresentation.Replacement = (_, _, _) => signalsDuringReplacement = fake.PresentationSignals.Count;

        await app.StartupFlow.RunStartupAsync([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(signalsDuringReplacement, Is.Zero);
            Assert.That(fake.PresentationSignals, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task RunStartup_SecondInstance_DoesNotWriteSignalAsync() {
        fake.Outcome = SingleInstanceOutcome.SignaledPrimary;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.PresentationSignals, Is.Empty);
    }

    private void EnableStartupMarker(bool isEnabled) {
        string? markerPath = isEnabled ? @"C:\DesktopKit.Tests\marker.json" : null;
        app.TestSupport = TestSupportEnvironment.Read(
            options.TestSupport,
            name => name == DesktopKitEnvironmentVariables.StartupMarker ? markerPath : null
        );
    }
}
