using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 依步驟表執行啟動流程：處理各步驟的啟用、取代、停止條件與掛鉤位置，實際動作交給 <see cref="IDesktopAppRuntime" />。
/// </summary>
internal sealed class DesktopAppStartupFlow {
    private readonly DesktopApp app;
    private readonly DesktopAppOptions options;
    private readonly IDesktopAppRuntime runtime;
    private readonly Action onHostStopping;
    private StartMinimizedOptions? startMinimizedOptions;
    private bool isRenderFailureRecoveryPrepared;

    internal DesktopAppStartupFlow(DesktopApp app, IDesktopAppRuntime runtime, Action onHostStopping) {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(onHostStopping);

        this.app = app;
        this.runtime = runtime;
        this.onHostStopping = onHostStopping;
        options = app.Options;
    }

    internal void RunConstruction() {
        VelopackStepOptions velopack = options.Velopack;
        if (!velopack.IsEnabled) {
            return;
        }

        if (velopack.Replacement is not null) {
            velopack.Replacement();
            return;
        }

        // MSIX 版由 Microsoft Store 更新，不執行 Velopack 啟動掛鉤。
        if (runtime.PackageIdentity.HasIdentity) {
            return;
        }

        runtime.RunVelopack(velopack);
    }

    internal async Task RunStartupAsync(IReadOnlyList<string> arguments) {
        ArgumentNullException.ThrowIfNull(arguments);

        // 不論重啟步驟是否啟用都先剔除重啟參數，使它們不會出現在 App 讀取的 Arguments 與單一執行個體轉送的參數中。
        ParsedRestartArguments restart = RenderFailureRestartArguments.Parse(arguments);
        app.Arguments = restart.Remaining;
        app.RenderFailureRestartTrigger = restart.Trigger;

        if (!RunWebView2Runtime()) {
            return;
        }

        RunWorkingDirectory();
        RunRenderFailurePreparation(restart);

        bool singleInstanceActive = false;
        if (options.SingleInstance.IsEnabled) {
            StartupDecision decision = RunSingleInstance(out singleInstanceActive);
            if (decision == StartupDecision.Stop) {
                return;
            }
        }

        if (!await RunStartupGuardAsync()) {
            return;
        }

        if (isRenderFailureRecoveryPrepared) {
            runtime.StartRenderFailureMonitoring(app, GetStartMinimizedOptions().Argument);
        }

        if (singleInstanceActive && options.Activation.IsEnabled) {
            runtime.SubscribeActivation(app, OnActivationRequested);
        }

        // 寫在訂閱啟用要求之後，測試端收到訊號時第二個執行個體即可要求還原視窗。
        // 只在啟動標記啟用時寫入；已進入結束流程時視窗可能已釋放，不寫。
        if (app.IsStartupMarkerEnabled && !app.ShutdownFlow.IsExiting) {
            runtime.WritePresentationSignal(app);
        }

        if (options.OnStarted is not null) {
            await options.OnStarted(app);
        }

        // 放在流程層而非初次顯示步驟，App 取代或停用初次顯示時仍會啟動。
        // OnStarted 等待期間可能已進入結束流程、容器已釋放，此時不啟動。
        if (options.StartUpdateServiceOnStartup && !app.ShutdownFlow.IsExiting) {
            runtime.StartUpdateService();
        }
    }

    private bool RunWebView2Runtime() {
        WebView2RuntimeStepOptions step = options.WebView2Runtime;
        if (!step.IsEnabled) {
            return true;
        }

        WebView2RuntimeOptions stepOptions = new();
        step.Configure?.Invoke(stepOptions, app);
        return step.Replacement is not null
            ? step.Replacement(stepOptions)
            : runtime.EnsureWebView2Runtime(stepOptions);
    }

    private void RunWorkingDirectory() {
        WorkingDirectoryStepOptions step = options.WorkingDirectory;
        if (!step.IsEnabled) {
            return;
        }

        WorkingDirectoryOptions stepOptions = new();
        step.Configure?.Invoke(stepOptions, app);
        if (step.Replacement is not null) {
            step.Replacement(stepOptions);
            return;
        }

        runtime.ApplyWorkingDirectory(stepOptions);
    }

    // 由前一個程序因繪圖執行緒失效而重啟時，先等舊程序結束才做單一執行個體協商，否則舊程序仍會回應啟用管道。
    private void RunRenderFailurePreparation(ParsedRestartArguments restart) {
        RenderFailureRecoveryStepOptions step = options.RenderFailureRecovery;
        if (!step.IsEnabled) {
            return;
        }

        RenderFailureRecoveryOptions stepOptions = new();
        step.Configure?.Invoke(stepOptions, app);
        stepOptions.Validate();

        if (restart.PreviousProcessId is { } previousProcessId) {
            PreviousProcessWaitResult result = runtime.WaitForPreviousProcess(previousProcessId, stepOptions.PreviousProcessExitTimeout);
            RenderFailureLog.PreviousProcessWaited(app.RenderFailureLogger, restart.Trigger, result);
            if (result == PreviousProcessWaitResult.TimedOut) {
                RenderFailureLog.PreviousProcessWaitTimedOut(app.RenderFailureLogger, stepOptions.PreviousProcessExitTimeout);
            }
        }

        runtime.PrepareRenderFailureRecovery(app, stepOptions);
        isRenderFailureRecoveryPrepared = true;
    }

    private StartupDecision RunSingleInstance(out bool isActive) {
        isActive = false;
        SingleInstanceStepOptions step = options.SingleInstance;
        SingleInstanceOptions stepOptions = new() {
            AppId = options.AppId,
            DisplayName = options.EffectiveDisplayName,
            ActivationArguments = app.Arguments
        };
        step.Configure?.Invoke(stepOptions, app);

        if (step.Replacement is not null) {
            return step.Replacement(stepOptions) ? StartupDecision.Continue : StartupDecision.Stop;
        }

        SingleInstanceNegotiation negotiation = runtime.NegotiateSingleInstance(app, stepOptions);
        switch (negotiation.Outcome) {
            case SingleInstanceOutcome.SignaledPrimary:
                runtime.Shutdown(0);
                return StartupDecision.Stop;
            case SingleInstanceOutcome.TimedOut:
                runtime.ShowMessage(negotiation.TimedOutMessage ?? "");
                runtime.Shutdown(1);
                return StartupDecision.Stop;
            default:
                isActive = true;
                return StartupDecision.Continue;
        }
    }

    private async Task<bool> RunStartupGuardAsync() {
        StartupGuardStepOptions step = options.StartupGuard;
        if (!step.IsEnabled) {
            // 關閉守衛時不攔截例外，由呼叫端與全域未處理例外攔截處理。
            await RunGuardedAsync(CancellationToken.None);
            return true;
        }

        StartupGuardOptions stepOptions = new();
        step.Configure?.Invoke(stepOptions, app);
        return step.Replacement is not null
            ? await step.Replacement(RunGuardedAsync, stepOptions)
            : await runtime.RunStartupGuardAsync(RunGuardedAsync, stepOptions);
    }

    private async Task RunGuardedAsync(CancellationToken cancellationToken) {
        if (options.OnBeforeServices is not null) {
            await options.OnBeforeServices(app, cancellationToken);
        }

        runtime.BuildHost(app);
        runtime.ObserveHostStopping(onHostStopping);

        bool attachHostToExceptionHandler = RunExceptionHandler();

        await runtime.StartHostAsync(cancellationToken);

        runtime.CreateMainWindow(app, attachHostToExceptionHandler);

        if (options.OnMainWindowCreated is not null) {
            await options.OnMainWindowCreated(app, cancellationToken);
        }

        await RunWindowPlacementAsync(cancellationToken);
        RunInitialPresentation();
    }

    // 回傳值表示預設攔截器已建立，主視窗建立之後須把宿主交給它。
    private bool RunExceptionHandler() {
        ExceptionHandlerStepOptions step = options.ExceptionHandler;
        if (!step.IsEnabled) {
            return false;
        }

        GlobalExceptionOptions stepOptions = new();

        // 在 Configure 之前設定，App 的 Configure 看得到這個值，可以包裝或清除；取代處理常式收到的選項同樣含有它。
        if (isRenderFailureRecoveryPrepared) {
            stepOptions.RenderFailureHandler = _ => runtime.RequestRenderFailureRestart(RenderFailureTrigger.Exception);
        }

        step.Configure?.Invoke(stepOptions, app);
        if (step.Replacement is not null) {
            runtime.AdoptExceptionHandler(step.Replacement(stepOptions, app));
            return false;
        }

        runtime.AttachExceptionHandler(stepOptions, app);
        return true;
    }

    private async Task RunWindowPlacementAsync(CancellationToken cancellationToken) {
        WindowPlacementStepOptions step = options.WindowPlacement;
        if (!step.IsEnabled) {
            return;
        }

        WindowPlacementOptions stepOptions = new();
        step.Configure?.Invoke(stepOptions, app);

        // 預設路徑與取代路徑都由入口接管回傳的資源，關閉視窗資源時第一個釋放。
        IDisposable? tracker = step.Replacement is not null
            ? await step.Replacement(app.MainWindow!, app, cancellationToken)
            : await runtime.AttachWindowPlacementAsync(app, stepOptions, cancellationToken);
        runtime.AdoptWindowPlacement(tracker);
    }

    private void RunInitialPresentation() {
        InitialPresentationStepOptions step = options.InitialPresentation;
        if (!step.IsEnabled) {
            runtime.ShowWindow(app);
            return;
        }

        StartMinimizedOptions minimizedOptions = GetStartMinimizedOptions();
        bool startMinimized = StartMinimized.IsRequested(app.Arguments, minimizedOptions)
            || (app.IsStartupTaskActivation && minimizedOptions.StartMinimizedOnStartupTask);

        if (step.Replacement is not null) {
            step.Replacement(app.MainWindow!, startMinimized, app.Tray);
            return;
        }

        runtime.PresentInitially(app, startMinimized);
    }

    // 初次顯示與啟用要求共用同一份最小化參數設定，Configure 只呼叫一次，停用或取代初次顯示時亦同。
    private StartMinimizedOptions GetStartMinimizedOptions() {
        if (startMinimizedOptions is null) {
            StartMinimizedOptions stepOptions = new();
            options.InitialPresentation.Configure?.Invoke(stepOptions, app);
            startMinimizedOptions = stepOptions;
        }

        return startMinimizedOptions;
    }

    // 處理常式已由執行層切回 UI 執行緒。
    private void OnActivationRequested(ActivationRequestedEventArgs e) {
        ActivationStepOptions step = options.Activation;
        if (step.Replacement is not null) {
            step.Replacement(e, app);
        } else if (!StartMinimized.IsRequested(e.Arguments, GetStartMinimizedOptions())) {
            // 開機自動啟動帶最小化參數時，既有執行個體不還原視窗。
            runtime.RestoreWindow(app);
        }

        app.RaiseActivationRequested(e);
    }

    private enum StartupDecision {
        Continue,
        Stop
    }
}
