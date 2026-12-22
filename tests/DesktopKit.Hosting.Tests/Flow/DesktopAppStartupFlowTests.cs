using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Wpf;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

[TestFixture]
internal sealed class DesktopAppStartupFlowTests {
    private static readonly DesktopAppStep[] FullSequence = [
        DesktopAppStep.WebView2Runtime,
        DesktopAppStep.WorkingDirectory,
        DesktopAppStep.RenderFailureRecovery,
        DesktopAppStep.SingleInstance,
        DesktopAppStep.StartupGuard,
        DesktopAppStep.BeforeServices,
        DesktopAppStep.BuildHost,
        DesktopAppStep.ExceptionHandler,
        DesktopAppStep.StartHost,
        DesktopAppStep.MainWindow,
        DesktopAppStep.MainWindowCreated,
        DesktopAppStep.WindowPlacement,
        DesktopAppStep.InitialPresentation,
        DesktopAppStep.RenderFailureMonitoring,
        DesktopAppStep.Activation,
        DesktopAppStep.Started
    ];

    private FakeDesktopAppRuntime fake = null!;
    private DesktopAppOptions options = null!;
    private DesktopApp app = null!;

    [SetUp]
    public void SetUp() {
        fake = new FakeDesktopAppRuntime();
        options = new DesktopAppOptions { AppId = "Test.App", RootComponentType = typeof(TestRootComponent) };
        options.OnBeforeServices = (_, _) => RecordHook(DesktopAppStep.BeforeServices);
        options.OnMainWindowCreated = (_, _) => RecordHook(DesktopAppStep.MainWindowCreated);
        options.OnStarted = _ => RecordHook(DesktopAppStep.Started);
        app = new DesktopApp(options, fake);
    }

    [Test]
    public async Task RunStartup_AllEnabled_RunsStepsInFixedOrderAsync() {
        await app.StartupFlow.RunStartupAsync(["--a"]);

        Assert.That(fake.Steps, Is.EqualTo(FullSequence));
    }

    [Test]
    public void RunConstruction_VelopackEnabled_RunsVelopack() {
        app.StartupFlow.RunConstruction();

        Assert.That(fake.Steps, Is.EqualTo(new[] { DesktopAppStep.Velopack }));
    }

    [Test]
    public void RunConstruction_VelopackDisabled_DoesNotRunVelopack() {
        options.Velopack.IsEnabled = false;

        app.StartupFlow.RunConstruction();

        Assert.That(fake.Steps, Is.Empty);
    }

    [Test]
    public void RunConstruction_VelopackReplaced_RunsReplacementOnly() {
        options.Velopack.Replacement = () => fake.Record(DesktopAppStep.Velopack);
        int configureCount = 0;
        options.Velopack.Configure = _ => configureCount++;

        app.StartupFlow.RunConstruction();

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps, Is.EqualTo(new[] { DesktopAppStep.Velopack }));
            Assert.That(configureCount, Is.Zero);
        }
    }

    [TestCase(DesktopAppStep.WebView2Runtime)]
    [TestCase(DesktopAppStep.WorkingDirectory)]
    [TestCase(DesktopAppStep.SingleInstance)]
    [TestCase(DesktopAppStep.StartupGuard)]
    [TestCase(DesktopAppStep.ExceptionHandler)]
    [TestCase(DesktopAppStep.WindowPlacement)]
    [TestCase(DesktopAppStep.Activation)]
    public async Task RunStartup_StepDisabled_SkipsOnlyThatStepAsync(DesktopAppStep step) {
        Disable(step);

        await app.StartupFlow.RunStartupAsync([]);

        IEnumerable<DesktopAppStep> expected = FullSequence.Where(item => item != step);
        if (step == DesktopAppStep.SingleInstance) {
            expected = expected.Where(item => item != DesktopAppStep.Activation);
        }

        Assert.That(fake.Steps, Is.EqualTo(expected));
    }

    [Test]
    public async Task RunStartup_InitialPresentationDisabled_ShowsWindowPlainlyAsync() {
        options.InitialPresentation.IsEnabled = false;

        await app.StartupFlow.RunStartupAsync(["--start-minimized"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps, Is.EqualTo(FullSequence));
            Assert.That(fake.ShownPlainly, Is.True);
            Assert.That(fake.PresentedStartMinimized, Is.Null);
        }
    }

    [Test]
    public async Task RunStartup_StartMinimizedArgument_PresentsMinimizedAsync() {
        await app.StartupFlow.RunStartupAsync(["--start-minimized"]);

        Assert.That(fake.PresentedStartMinimized, Is.True);
    }

    [TestCase(DesktopAppStep.WebView2Runtime)]
    [TestCase(DesktopAppStep.WorkingDirectory)]
    [TestCase(DesktopAppStep.SingleInstance)]
    [TestCase(DesktopAppStep.StartupGuard)]
    [TestCase(DesktopAppStep.ExceptionHandler)]
    [TestCase(DesktopAppStep.WindowPlacement)]
    [TestCase(DesktopAppStep.InitialPresentation)]
    public async Task RunStartup_StepReplaced_CallsReplacementAtSamePositionAsync(DesktopAppStep step) {
        Replace(step);

        await app.StartupFlow.RunStartupAsync([]);

        IEnumerable<DesktopAppStep> expected = FullSequence;
        if (step == DesktopAppStep.SingleInstance) {
            // 取代後不訂閱啟用要求。
            expected = expected.Where(item => item != DesktopAppStep.Activation);
        }

        Assert.That(fake.Steps, Is.EqualTo(expected));
    }

    [Test]
    public async Task RunStartup_ActivationReplaced_CallsReplacementWhenActivationRequestedAsync() {
        List<string> received = [];
        options.Activation.Replacement = (e, _) => received.AddRange(e.Arguments);
        List<string> raised = [];
        app.ActivationRequested += (_, e) => raised.AddRange(e.Arguments);
        await app.StartupFlow.RunStartupAsync([]);

        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--route=a"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps, Is.EqualTo(FullSequence));
            Assert.That(received, Is.EqualTo(new[] { "--route=a" }));
            Assert.That(raised, Is.EqualTo(new[] { "--route=a" }));
            Assert.That(fake.RestoreCount, Is.Zero);
        }
    }

    [Test]
    public async Task RunStartup_ActivationDefault_RestoresWindowUnlessStartMinimizedAsync() {
        List<string> raised = [];
        app.ActivationRequested += (_, e) => raised.AddRange(e.Arguments);
        await app.StartupFlow.RunStartupAsync([]);

        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--route=a"));
        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--start-minimized"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.RestoreCount, Is.EqualTo(1));
            Assert.That(raised, Is.EqualTo(new[] { "--route=a", "--start-minimized" }));
        }
    }

    [Test]
    public async Task RunStartup_ActivationCustomArgument_RestoresUnlessCustomArgumentAsync() {
        options.InitialPresentation.Configure = (stepOptions, _) => stepOptions.Argument = "--tray";
        await app.StartupFlow.RunStartupAsync([]);

        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--tray"));
        int restoreCountAfterCustom = fake.RestoreCount;
        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--start-minimized"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(restoreCountAfterCustom, Is.Zero);
            Assert.That(fake.RestoreCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task RunStartup_ActivationCustomArgumentWithInitialPresentationDisabled_UsesConfiguredArgumentAsync() {
        options.InitialPresentation.IsEnabled = false;
        options.InitialPresentation.Configure = (stepOptions, _) => stepOptions.Argument = "--tray";
        await app.StartupFlow.RunStartupAsync([]);

        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--tray"));
        int restoreCountAfterCustom = fake.RestoreCount;
        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--start-minimized"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(restoreCountAfterCustom, Is.Zero);
            Assert.That(fake.RestoreCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task RunStartup_ActivationCustomArgumentWithInitialPresentationReplaced_UsesConfiguredArgumentAsync() {
        options.InitialPresentation.Configure = (stepOptions, _) => stepOptions.Argument = "--tray";
        options.InitialPresentation.Replacement = (_, _, _) => fake.Record(DesktopAppStep.InitialPresentation);
        await app.StartupFlow.RunStartupAsync([]);

        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--tray"));

        Assert.That(fake.RestoreCount, Is.Zero);
    }

    [Test]
    public async Task RunStartup_InitialPresentationAndActivation_ConfiguresStartMinimizedOnceAsync() {
        int configureCount = 0;
        options.InitialPresentation.Configure = (_, _) => configureCount++;
        await app.StartupFlow.RunStartupAsync([]);

        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--a"));
        fake.ActivationHandler!(FakeDesktopAppRuntime.CreateActivationArgs("--b"));

        Assert.That(configureCount, Is.EqualTo(1));
    }

    [Test]
    public async Task RunStartup_WebView2Unavailable_StopsAfterRuntimeCheckAsync() {
        fake.WebView2Available = false;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.Steps, Is.EqualTo(new[] { DesktopAppStep.WebView2Runtime }));
    }

    [Test]
    public async Task RunStartup_SignaledPrimary_ShutsDownWithZeroAndStopsAsync() {
        fake.Outcome = SingleInstanceOutcome.SignaledPrimary;

        await app.StartupFlow.RunStartupAsync([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps, Is.EqualTo(new[] {
                DesktopAppStep.WebView2Runtime,
                DesktopAppStep.WorkingDirectory,
                DesktopAppStep.RenderFailureRecovery,
                DesktopAppStep.SingleInstance
            }));
            Assert.That(fake.ShutdownCodes, Is.EqualTo(new[] { 0 }));
        }
    }

    [Test]
    public async Task RunStartup_TimedOut_ShowsMessageAndShutsDownWithOneAsync() {
        fake.Outcome = SingleInstanceOutcome.TimedOut;

        await app.StartupFlow.RunStartupAsync([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps.Last(), Is.EqualTo(DesktopAppStep.SingleInstance));
            Assert.That(fake.Messages, Is.EqualTo(new[] { "逾時訊息" }));
            Assert.That(fake.ShutdownCodes, Is.EqualTo(new[] { 1 }));
        }
    }

    [Test]
    public async Task RunStartup_GuardReturnsFalse_DoesNotSubscribeActivationAsync() {
        fake.GuardResult = false;

        await app.StartupFlow.RunStartupAsync([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.Activation));
            Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.Started));
        }
    }

    [Test]
    public async Task RunStartup_HooksRunAtDefinedPositionsAsync() {
        await app.StartupFlow.RunStartupAsync([]);

        List<DesktopAppStep> steps = fake.Steps;
        using (Assert.EnterMultipleScope()) {
            Assert.That(steps.IndexOf(DesktopAppStep.BeforeServices), Is.EqualTo(steps.IndexOf(DesktopAppStep.StartupGuard) + 1));
            Assert.That(steps.IndexOf(DesktopAppStep.MainWindowCreated), Is.EqualTo(steps.IndexOf(DesktopAppStep.MainWindow) + 1));
            Assert.That(steps.IndexOf(DesktopAppStep.Started), Is.EqualTo(steps.IndexOf(DesktopAppStep.Activation) + 1));
        }
    }

    [Test]
    public async Task RunStartup_ExceptionHandlerReplaced_DoesNotSetHostAsync() {
        options.ExceptionHandler.Replacement = (_, _) => null;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.AttachHostToExceptionHandler, Is.False);
    }

    [Test]
    public async Task RunStartup_ExceptionHandlerDefault_SetsHostAsync() {
        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.AttachHostToExceptionHandler, Is.True);
    }

    [Test]
    public async Task RunStartup_ExceptionHandlerDisabled_DoesNotSetHostAsync() {
        options.ExceptionHandler.IsEnabled = false;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.AttachHostToExceptionHandler, Is.False);
    }

    [Test]
    public async Task RunStartup_SingleInstanceConfigure_DefaultsAppIdDisplayNameAndArgumentsAsync() {
        options.DisplayName = "顯示名稱";
        SingleInstanceOptions? captured = null;
        options.SingleInstance.Configure = (stepOptions, _) => captured = stepOptions;

        await app.StartupFlow.RunStartupAsync(["--x"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(captured!.AppId, Is.EqualTo("Test.App"));
            Assert.That(captured.DisplayName, Is.EqualTo("顯示名稱"));
            Assert.That(captured.ActivationArguments, Is.EqualTo(new[] { "--x" }));
        }
    }

    [Test]
    public async Task RunStartup_StartupGuardDisabled_DoesNotCatchStartupExceptionAsync() {
        options.StartupGuard.IsEnabled = false;
        fake.ThrowAt(DesktopAppStep.BuildHost);

        await Assert.ThrowsAsync<InvalidOperationException>(() => app.StartupFlow.RunStartupAsync([]));

        Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.StartupGuard));
    }

    [Test]
    public async Task RunStartup_Enabled_StartsMonitoringWithStartMinimizedArgumentAsync() {
        options.InitialPresentation.Configure = (minimized, _) => minimized.Argument = "--tray";

        await app.StartupFlow.RunStartupAsync([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.MonitoringStartMinimizedArgument, Is.EqualTo("--tray"));
            Assert.That(fake.Steps.IndexOf(DesktopAppStep.RenderFailureMonitoring), Is.GreaterThan(fake.Steps.IndexOf(DesktopAppStep.InitialPresentation)));
            Assert.That(fake.Steps.IndexOf(DesktopAppStep.RenderFailureMonitoring), Is.LessThan(fake.Steps.IndexOf(DesktopAppStep.Activation)));
        }
    }

    [Test]
    public async Task RunStartup_StartupGuardFails_DoesNotStartMonitoringAsync() {
        fake.GuardResult = false;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.RenderFailureMonitoring));
    }

    [Test]
    public async Task RunStartup_ActivationDisabled_StillStartsMonitoringAsync() {
        options.Activation.IsEnabled = false;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.Steps, Does.Contain(DesktopAppStep.RenderFailureMonitoring));
    }

    [Test]
    public async Task RunStartup_RecoveryDisabled_SkipsPreparationAsync() {
        options.RenderFailureRecovery.IsEnabled = false;

        await app.StartupFlow.RunStartupAsync([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps, Is.EqualTo(FullSequence.Where(step => step is not (DesktopAppStep.RenderFailureRecovery or DesktopAppStep.RenderFailureMonitoring))));
            Assert.That(fake.PreparedRecoveryOptions, Is.Null);
        }
    }

    [Test]
    public async Task RunStartup_RecoveryEnabled_PreparesWithConfiguredOptionsAsync() {
        RenderFailureRecoveryOptions? configured = null;
        options.RenderFailureRecovery.Configure = (stepOptions, _) => {
            stepOptions.MaxRestarts = 5;
            configured = stepOptions;
        };

        await app.StartupFlow.RunStartupAsync([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.PreparedRecoveryOptions, Is.SameAs(configured));
            Assert.That(fake.PreparedRecoveryOptions!.MaxRestarts, Is.EqualTo(5));
        }
    }

    [Test]
    public async Task RunStartup_ExceptionHandlerConfigure_ReceivesRenderFailureHandlerThatRequestsExceptionRestartAsync() {
        Action<Exception>? handler = null;
        options.ExceptionHandler.Configure = (stepOptions, _) => handler = stepOptions.RenderFailureHandler;

        await app.StartupFlow.RunStartupAsync([]);
        handler!(new InvalidOperationException("x"));

        using (Assert.EnterMultipleScope()) {
            Assert.That(handler, Is.Not.Null);
            Assert.That(fake.RestartRequests, Is.EqualTo(new[] { RenderFailureTrigger.Exception }));
        }
    }

    [Test]
    public async Task RunStartup_ExceptionHandlerReplacement_ReceivesRenderFailureHandlerAsync() {
        Action<Exception>? handler = null;
        options.ExceptionHandler.Replacement = (stepOptions, _) => {
            handler = stepOptions.RenderFailureHandler;
            return null;
        };

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(handler, Is.Not.Null);
    }

    [Test]
    public async Task RunStartup_RecoveryDisabled_RenderFailureHandlerIsNullAsync() {
        options.RenderFailureRecovery.IsEnabled = false;
        bool configured = false;
        Action<Exception>? handler = null;
        options.ExceptionHandler.Configure = (stepOptions, _) => {
            handler = stepOptions.RenderFailureHandler;
            configured = true;
        };

        await app.StartupFlow.RunStartupAsync([]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(configured, Is.True);
            Assert.That(handler, Is.Null);
        }
    }

    [Test]
    public async Task RunStartup_RestartArguments_SetsTriggerAndRemovesThemFromArgumentsAsync() {
        await app.StartupFlow.RunStartupAsync([
            "--a",
            "--desktopkit-restart-after=1234",
            "--desktopkit-restart-trigger=unresponsive",
            "--b"
        ]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(app.RenderFailureRestartTrigger, Is.EqualTo(RenderFailureTrigger.Unresponsive));
            Assert.That(app.Arguments, Is.EqualTo(new[] { "--a", "--b" }));
            Assert.That(app.Arguments, Has.None.StartWith("--desktopkit-restart-"));
        }
    }

    [Test]
    public async Task RunStartup_NoRestartArguments_TriggerIsNullAndDoesNotWaitAsync() {
        await app.StartupFlow.RunStartupAsync(["--a"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(app.RenderFailureRestartTrigger, Is.Null);
            Assert.That(fake.PreviousProcessWaits, Is.Empty);
            Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.PreviousProcessWait));
        }
    }

    [Test]
    public async Task RunStartup_PreviousProcessId_WaitsBetweenWorkingDirectoryAndSingleInstanceAsync() {
        await app.StartupFlow.RunStartupAsync(["--desktopkit-restart-after=1234", "--desktopkit-restart-trigger=exception"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.Steps, Is.EqualTo(InsertAfter(FullSequence, DesktopAppStep.WorkingDirectory, DesktopAppStep.PreviousProcessWait)));
            Assert.That(fake.PreviousProcessWaits, Is.EqualTo(new[] { (1234, TimeSpan.FromSeconds(30)) }));
        }
    }

    [Test]
    public async Task RunStartup_PreviousProcessId_SingleInstanceActivationArgumentsExcludeRestartArgumentsAsync() {
        IReadOnlyList<string>? activationArguments = null;
        options.SingleInstance.Configure = (stepOptions, _) => activationArguments = stepOptions.ActivationArguments;

        await app.StartupFlow.RunStartupAsync(["--route=a", "--desktopkit-restart-after=1234", "--desktopkit-restart-trigger=exception"]);

        Assert.That(activationArguments, Is.EqualTo(new[] { "--route=a" }));
    }

    [Test]
    public async Task RunStartup_RecoveryDisabled_StripsArgumentsAndSetsTriggerButDoesNotWaitAsync() {
        options.RenderFailureRecovery.IsEnabled = false;

        await app.StartupFlow.RunStartupAsync(["--a", "--desktopkit-restart-after=1234", "--desktopkit-restart-trigger=exception"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(app.Arguments, Is.EqualTo(new[] { "--a" }));
            Assert.That(app.RenderFailureRestartTrigger, Is.EqualTo(RenderFailureTrigger.Exception));
            Assert.That(fake.PreviousProcessWaits, Is.Empty);
            Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.PreviousProcessWait));
        }
    }

    [TestCase("0")]
    [TestCase("-5")]
    [TestCase("abc")]
    [TestCase("")]
    public async Task RunStartup_InvalidPreviousProcessId_DoesNotWaitAsync(string value) {
        await app.StartupFlow.RunStartupAsync(["--desktopkit-restart-after=" + value, "--desktopkit-restart-trigger=exception"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.PreviousProcessWaits, Is.Empty);
            Assert.That(app.RenderFailureRestartTrigger, Is.EqualTo(RenderFailureTrigger.Exception));
        }
    }

    [Test]
    public async Task RunStartup_UnknownTrigger_TriggerIsNullButStillWaitsAsync() {
        await app.StartupFlow.RunStartupAsync(["--desktopkit-restart-after=1234", "--desktopkit-restart-trigger=crash"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(app.RenderFailureRestartTrigger, Is.Null);
            Assert.That(fake.PreviousProcessWaits, Has.Count.EqualTo(1));
            Assert.That(app.Arguments, Is.Empty);
        }
    }

    [Test]
    public async Task RunStartup_ConfigureAdjustsTimeout_PassesConfiguredTimeoutToWaitAsync() {
        RenderFailureRecoveryOptions? captured = null;
        options.RenderFailureRecovery.Configure = (stepOptions, _) => {
            stepOptions.PreviousProcessExitTimeout = TimeSpan.FromSeconds(5);
            captured = stepOptions;
        };

        await app.StartupFlow.RunStartupAsync(["--desktopkit-restart-after=1234"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(captured, Is.Not.Null);
            Assert.That(fake.PreviousProcessWaits, Is.EqualTo(new[] { (1234, TimeSpan.FromSeconds(5)) }));
        }
    }

    [Test]
    public async Task RunStartup_ConfigureRuns_BeforeAnyOtherRenderFailureStepAsync() {
        List<string> order = [];
        options.RenderFailureRecovery.Configure = (_, _) => order.Add("configure");
        fake.PreviousProcessWaitObserver = () => order.Add("wait");

        await app.StartupFlow.RunStartupAsync(["--desktopkit-restart-after=1234"]);

        Assert.That(order, Is.EqualTo(new[] { "configure", "wait" }));
    }

    [Test]
    public async Task RunStartup_ConfigureSetsInvalidValue_ThrowsArgumentOutOfRangeExceptionAsync() {
        options.RenderFailureRecovery.Configure = (stepOptions, _) => stepOptions.MaxRestarts = 0;

        ArgumentOutOfRangeException? exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => app.StartupFlow.RunStartupAsync([])
        );

        using (Assert.EnterMultipleScope()) {
            Assert.That(exception!.ParamName, Is.EqualTo(nameof(RenderFailureRecoveryOptions.MaxRestarts)));
            Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.SingleInstance));
        }
    }

    [TestCase(PreviousProcessWaitResult.Exited, false)]
    [TestCase(PreviousProcessWaitResult.NotRunning, false)]
    [TestCase(PreviousProcessWaitResult.Reused, false)]
    [TestCase(PreviousProcessWaitResult.TimedOut, true)]
    public async Task RunStartup_PreviousProcessWaited_LogsResultAndLogsTimeoutOnlyWhenTimedOutAsync(
        PreviousProcessWaitResult result,
        bool expectTimeoutLog
    ) {
        fake.PreviousProcessResult = result;
        ListLogger<DesktopApp> logger = new();

        await app.StartupFlow.RunStartupAsync(["--desktopkit-restart-after=1234", "--desktopkit-restart-trigger=unresponsive"]);
        app.RenderFailureLogger.Connect(logger);

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4910), Is.EqualTo(1));
            Assert.That(logger.Entries.Any(entry => entry.EventId.Id == 4911), Is.EqualTo(expectTimeoutLog));
            Assert.That(logger.Entries.First(entry => entry.EventId.Id == 4910).Message, Does.Contain(result.ToString()));
        }
    }

    [Test]
    public async Task RunStartup_NoPreviousProcessId_LogsNothingAsync() {
        ListLogger<DesktopApp> logger = new();

        await app.StartupFlow.RunStartupAsync(["--a"]);
        app.RenderFailureLogger.Connect(logger);

        Assert.That(logger.Entries, Is.Empty);
    }

    [Test]
    public async Task RunStartup_StartUpdateServiceNotEnabled_DoesNotStartUpdateServiceAsync() {
        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.StartUpdateService));
    }

    [Test]
    public async Task RunStartup_StartUpdateServiceEnabled_StartsAfterOnStartedAsync() {
        options.StartUpdateServiceOnStartup = true;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.Steps, Is.EqualTo(InsertAfter(FullSequence, DesktopAppStep.Started, DesktopAppStep.StartUpdateService)));
    }

    [Test]
    public async Task RunStartup_StartUpdateServiceWithoutOnStartedHook_StartsUpdateServiceAsync() {
        options.StartUpdateServiceOnStartup = true;
        options.OnStarted = null;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.Steps.Last(), Is.EqualTo(DesktopAppStep.StartUpdateService));
    }

    [Test]
    public async Task RunStartup_HiddenStart_StartsUpdateServiceAsync() {
        options.StartUpdateServiceOnStartup = true;

        await app.StartupFlow.RunStartupAsync(["--start-minimized"]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(fake.PresentedStartMinimized, Is.True);
            Assert.That(fake.Steps, Does.Contain(DesktopAppStep.StartUpdateService));
        }
    }

    [Test]
    public async Task RunStartup_InitialPresentationReplaced_StartsUpdateServiceAsync() {
        options.StartUpdateServiceOnStartup = true;
        Replace(DesktopAppStep.InitialPresentation);

        await app.StartupFlow.RunStartupAsync(["--start-minimized"]);

        Assert.That(fake.Steps, Does.Contain(DesktopAppStep.StartUpdateService));
    }

    [Test]
    public async Task RunStartup_InitialPresentationDisabledWithUpdateService_StartsUpdateServiceAsync() {
        options.StartUpdateServiceOnStartup = true;
        options.InitialPresentation.IsEnabled = false;

        await app.StartupFlow.RunStartupAsync(["--start-minimized"]);

        Assert.That(fake.Steps, Does.Contain(DesktopAppStep.StartUpdateService));
    }

    [TestCase(SingleInstanceOutcome.SignaledPrimary)]
    [TestCase(SingleInstanceOutcome.TimedOut)]
    public async Task RunStartup_NotPrimaryInstance_DoesNotStartUpdateServiceAsync(SingleInstanceOutcome outcome) {
        options.StartUpdateServiceOnStartup = true;
        fake.Outcome = outcome;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.StartUpdateService));
    }

    [Test]
    public async Task RunStartup_GuardReturnsFalse_DoesNotStartUpdateServiceAsync() {
        options.StartUpdateServiceOnStartup = true;
        fake.GuardResult = false;

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.StartUpdateService));
    }

    [Test]
    public async Task RunStartup_ExitStartedDuringOnStarted_DoesNotStartUpdateServiceAsync() {
        options.StartUpdateServiceOnStartup = true;
        options.OnStarted = _ => {
            app.ShutdownFlow.Run();
            return Task.CompletedTask;
        };

        await app.StartupFlow.RunStartupAsync([]);

        Assert.That(fake.Steps, Does.Not.Contain(DesktopAppStep.StartUpdateService));
    }

    private static DesktopAppStep[] InsertAfter(DesktopAppStep[] sequence, DesktopAppStep anchor, DesktopAppStep inserted) {
        List<DesktopAppStep> result = [.. sequence];
        result.Insert(result.IndexOf(anchor) + 1, inserted);
        return [.. result];
    }

    private Task RecordHook(DesktopAppStep step) {
        fake.Record(step);
        return Task.CompletedTask;
    }

    private void Disable(DesktopAppStep step) {
        switch (step) {
            case DesktopAppStep.WebView2Runtime:
                options.WebView2Runtime.IsEnabled = false;
                break;
            case DesktopAppStep.WorkingDirectory:
                options.WorkingDirectory.IsEnabled = false;
                break;
            case DesktopAppStep.SingleInstance:
                options.SingleInstance.IsEnabled = false;
                break;
            case DesktopAppStep.StartupGuard:
                options.StartupGuard.IsEnabled = false;
                break;
            case DesktopAppStep.ExceptionHandler:
                options.ExceptionHandler.IsEnabled = false;
                break;
            case DesktopAppStep.WindowPlacement:
                options.WindowPlacement.IsEnabled = false;
                break;
            case DesktopAppStep.Activation:
                options.Activation.IsEnabled = false;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(step));
        }
    }

    private void Replace(DesktopAppStep step) {
        switch (step) {
            case DesktopAppStep.WebView2Runtime:
                options.WebView2Runtime.Replacement = _ => {
                    fake.Record(step);
                    return true;
                };
                break;
            case DesktopAppStep.WorkingDirectory:
                options.WorkingDirectory.Replacement = _ => fake.Record(step);
                break;
            case DesktopAppStep.SingleInstance:
                options.SingleInstance.Replacement = _ => {
                    fake.Record(step);
                    return true;
                };
                break;
            case DesktopAppStep.StartupGuard:
                options.StartupGuard.Replacement = async (startup, _) => {
                    fake.Record(step);
                    await startup(CancellationToken.None);
                    return true;
                };
                break;
            case DesktopAppStep.ExceptionHandler:
                options.ExceptionHandler.Replacement = (_, _) => {
                    fake.Record(step);
                    return null;
                };
                break;
            case DesktopAppStep.WindowPlacement:
                options.WindowPlacement.Replacement = (_, _, _) => {
                    fake.Record(step);
                    return Task.FromResult<IDisposable?>(null);
                };
                break;
            case DesktopAppStep.InitialPresentation:
                options.InitialPresentation.Replacement = (_, _, _) => fake.Record(step);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(step));
        }
    }
}
