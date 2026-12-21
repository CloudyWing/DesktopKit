using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class DesktopAppShutdownFlowTests {
    private static readonly DesktopAppStep[] FullSequence = [
        DesktopAppStep.StopRenderFailureMonitoring,
        DesktopAppStep.CaptureUpdateService,
        DesktopAppStep.StopHost,
        DesktopAppStep.DisposeExceptionHandler,
        DesktopAppStep.Exiting,
        DesktopAppStep.ReleaseWindow,
        DesktopAppStep.DisposeHost,
        DesktopAppStep.DisposeSingleInstance,
        DesktopAppStep.ApplyUpdateOnExit
    ];

    private FakeDesktopAppRuntime fake = null!;
    private DesktopAppOptions options = null!;
    private DesktopApp app = null!;

    [SetUp]
    public void SetUp() {
        fake = new FakeDesktopAppRuntime { HostBuilt = true };
        options = new DesktopAppOptions { AppId = "Test.App", RootComponentType = typeof(TestRootComponent) };
        options.OnExiting = _ => fake.Record(DesktopAppStep.Exiting);
        app = new DesktopApp(options, fake);
    }

    [Test]
    public void Run_AllCreated_RunsStepsInFixedOrderWithApplyLast() {
        app.ShutdownFlow.Run();

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps, Is.EqualTo(FullSequence));
            Assert.That(fake.Steps.Last(), Is.EqualTo(DesktopAppStep.ApplyUpdateOnExit));
        }
    }

    [TestCase(DesktopAppStep.StopRenderFailureMonitoring)]
    [TestCase(DesktopAppStep.StopHost)]
    [TestCase(DesktopAppStep.DisposeExceptionHandler)]
    [TestCase(DesktopAppStep.Exiting)]
    [TestCase(DesktopAppStep.ReleaseWindow)]
    [TestCase(DesktopAppStep.DisposeHost)]
    [TestCase(DesktopAppStep.DisposeSingleInstance)]
    public void Run_StepThrows_ContinuesRemainingSteps(DesktopAppStep step) {
        fake.ThrowAt(step);

        Assert.DoesNotThrow(() => app.ShutdownFlow.Run());

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps, Is.EqualTo(FullSequence));
            Assert.That(fake.Failures.Select(failure => failure.Step), Is.EqualTo(new[] { step }));
        }
    }

    [Test]
    public void Run_HostNotBuilt_SkipsHostStepsAndApply() {
        fake.HostBuilt = false;

        app.ShutdownFlow.Run();

        Assert.That(fake.Steps, Is.EqualTo(new[] {
            DesktopAppStep.StopRenderFailureMonitoring,
            DesktopAppStep.DisposeExceptionHandler,
            DesktopAppStep.Exiting,
            DesktopAppStep.ReleaseWindow,
            DesktopAppStep.DisposeSingleInstance
        }));
    }

    [Test]
    public void Run_Always_StopsRenderFailureMonitoringFirst() {
        app.ShutdownFlow.Run();

        Assert.That(fake.Steps.First(), Is.EqualTo(DesktopAppStep.StopRenderFailureMonitoring));
    }

    [Test]
    public void Run_StopRenderFailureMonitoringRuns_WhileExitingIsAlreadyTrue() {
        bool? exitingAtStop = null;
        fake.StopMonitoringObserver = () => exitingAtStop = app.ShutdownFlow.IsExiting;

        app.ShutdownFlow.Run();

        Assert.That(exitingAtStop, Is.True);
    }

    [Test]
    public void IsExiting_BeforeRun_IsFalse() {
        using (Assert.EnterMultipleScope()) {
            Assert.That(app.ShutdownFlow.IsExiting, Is.False);
            Assert.That(app.ShutdownFlow.IsExitRequested, Is.False);
        }
    }

    [Test]
    public void Run_ApplyUpdateOnExitDisabled_DoesNotApply() {
        options.ApplyUpdateOnExit = false;

        app.ShutdownFlow.Run();

        Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.ApplyUpdateOnExit));
    }

    [Test]
    public void Run_UpdateServiceNotRegistered_SkipsApply() {
        fake.UpdateServiceRegistered = false;

        app.ShutdownFlow.Run();

        Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.ApplyUpdateOnExit));
    }

    [Test]
    public void ApplicationStopping_BeforeExit_RequestsExitOnce() {
        app.ShutdownFlow.OnApplicationStopping();
        app.ShutdownFlow.OnApplicationStopping();

        Assert.That(fake.ExitRequests, Is.EqualTo(1));
    }

    [Test]
    public void ApplicationStopping_BeforeExit_SetsIsExitRequestedButNotIsExiting() {
        app.ShutdownFlow.OnApplicationStopping();

        using (Assert.EnterMultipleScope()) {
            Assert.That(app.ShutdownFlow.IsExitRequested, Is.True);
            Assert.That(app.ShutdownFlow.IsExiting, Is.False);
        }
    }

    [Test]
    public void ApplicationStopping_DuringExit_DoesNotRequestExit() {
        options.OnExiting = _ => app.ShutdownFlow.OnApplicationStopping();

        app.ShutdownFlow.Run();
        app.ShutdownFlow.OnApplicationStopping();

        Assert.That(fake.ExitRequests, Is.Zero);
    }
}
