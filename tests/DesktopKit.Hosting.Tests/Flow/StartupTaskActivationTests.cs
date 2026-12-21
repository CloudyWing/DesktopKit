using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class StartupTaskActivationTests {
    private FakeDesktopAppRuntime fake = null!;
    private DesktopAppOptions options = null!;

    [SetUp]
    public void SetUp() {
        fake = new FakeDesktopAppRuntime();
        options = new DesktopAppOptions { AppId = "Test.App", RootComponentType = typeof(TestRootComponent) };
    }

    [Test]
    public async Task RunStartup_StartupTaskActivationAndPreferenceOn_StartsMinimizedAsync() {
        fake.StartupTaskActivation = true;
        options.InitialPresentation.Configure = (stepOptions, _) => stepOptions.StartMinimizedOnStartupTask = true;
        DesktopApp app = new(options, fake);

        await app.StartupFlow.RunStartupAsync([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(app.IsStartupTaskActivation, Is.True);
            Assert.That(fake.PresentedStartMinimized, Is.True);
        }
    }

    [Test]
    public async Task RunStartup_StartupTaskActivationButPreferenceOff_DoesNotStartMinimizedAsync() {
        fake.StartupTaskActivation = true;
        DesktopApp app = new(options, fake);

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.PresentedStartMinimized, Is.False);
    }

    [Test]
    public async Task RunStartup_PreferenceOnButNotStartupTaskActivation_DoesNotStartMinimizedAsync() {
        options.InitialPresentation.Configure = (stepOptions, _) => stepOptions.StartMinimizedOnStartupTask = true;
        DesktopApp app = new(options, fake);

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.PresentedStartMinimized, Is.False);
    }

    [Test]
    public async Task RunStartup_StartMinimizedArgumentWithoutStartupTask_StartsMinimizedAsync() {
        DesktopApp app = new(options, fake);

        await app.StartupFlow.RunStartupAsync(["--start-minimized"]);

        Assert.That(fake.PresentedStartMinimized, Is.True);
    }

    [Test]
    public async Task Construct_ThenRunStartup_DetectsStartupTaskActivationOnlyOnceAsync() {
        fake.StartupTaskActivation = true;
        DesktopApp app = new(options, fake);

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.DetectStartupTaskActivationCount, Is.EqualTo(1));
    }
}
