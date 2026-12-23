using System.Reflection;
using System.Windows;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

/// <summary>
/// 記錄 <see cref="DesktopAppStep" /> 呼叫序列的手寫替身，可設定各步驟的回傳與擲出。
/// </summary>
internal sealed class FakeDesktopAppRuntime : IDesktopAppRuntime {
    private readonly HashSet<DesktopAppStep> throwOn = [];

    public Application Application => null!;

    public bool HostBuilt { get; set; }

    public bool IsHostBuilt => HostBuilt;

    public IPackageIdentity PackageIdentity { get; set; } = NoPackageIdentity.Instance;

    public bool StartupTaskActivation { get; set; }

    public int DetectStartupTaskActivationCount { get; private set; }

    public bool DetectStartupTaskActivation() {
        DetectStartupTaskActivationCount++;
        return StartupTaskActivation;
    }

    public List<DesktopAppStep> Steps { get; } = [];

    public bool WebView2Available { get; set; } = true;

    public SingleInstanceOutcome Outcome { get; set; } = SingleInstanceOutcome.Primary;

    public bool GuardResult { get; set; } = true;

    public bool UpdateServiceRegistered { get; set; } = true;

    public PreviousProcessWaitResult PreviousProcessResult { get; set; } = PreviousProcessWaitResult.Exited;

    public List<(int ProcessId, TimeSpan Timeout)> PreviousProcessWaits { get; } = [];

    public Action? PreviousProcessWaitObserver { get; set; }

    public RenderFailureRecoveryOptions? PreparedRecoveryOptions { get; private set; }

    public List<RenderFailureTrigger> RestartRequests { get; } = [];

    public string? MonitoringStartMinimizedArgument { get; private set; }

    public Action? StopMonitoringObserver { get; set; }

    public List<int> ShutdownCodes { get; } = [];

    public List<string> Messages { get; } = [];

    public int ExitRequests { get; private set; }

    public bool? AttachHostToExceptionHandler { get; private set; }

    public bool ShownPlainly { get; private set; }

    public bool? PresentedStartMinimized { get; private set; }

    public Action<ActivationRequestedEventArgs>? ActivationHandler { get; private set; }

    public int RestoreCount { get; private set; }

    public List<(DesktopAppStep Step, Exception Exception)> Failures { get; } = [];

    public void ThrowAt(DesktopAppStep step) {
        throwOn.Add(step);
    }

    public void Record(DesktopAppStep step) {
        Steps.Add(step);
        if (throwOn.Contains(step)) {
            throw new InvalidOperationException($"{step} 失敗");
        }
    }

    public static ActivationRequestedEventArgs CreateActivationArgs(params string[] arguments) {
        ConstructorInfo constructor = typeof(ActivationRequestedEventArgs).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single();
        return (ActivationRequestedEventArgs)constructor.Invoke([arguments, false]);
    }

    public void RunVelopack(VelopackStepOptions options) {
        Record(DesktopAppStep.Velopack);
    }

    public bool EnsureWebView2Runtime(WebView2RuntimeOptions options) {
        Record(DesktopAppStep.WebView2Runtime);
        return WebView2Available;
    }

    public void ApplyWorkingDirectory(WorkingDirectoryOptions options) {
        Record(DesktopAppStep.WorkingDirectory);
    }

    public PreviousProcessWaitResult WaitForPreviousProcess(int processId, TimeSpan timeout) {
        PreviousProcessWaits.Add((processId, timeout));
        PreviousProcessWaitObserver?.Invoke();
        Record(DesktopAppStep.PreviousProcessWait);
        return PreviousProcessResult;
    }

    public void PrepareRenderFailureRecovery(DesktopApp app, RenderFailureRecoveryOptions options) {
        PreparedRecoveryOptions = options;
        Record(DesktopAppStep.RenderFailureRecovery);
    }

    public void StartRenderFailureMonitoring(DesktopApp app, string startMinimizedArgument) {
        MonitoringStartMinimizedArgument = startMinimizedArgument;
        Record(DesktopAppStep.RenderFailureMonitoring);
    }

    public void StopRenderFailureMonitoring() {
        StopMonitoringObserver?.Invoke();
        Record(DesktopAppStep.StopRenderFailureMonitoring);
    }

    public void RequestRenderFailureRestart(RenderFailureTrigger trigger) {
        RestartRequests.Add(trigger);
    }

    public SingleInstanceNegotiation NegotiateSingleInstance(DesktopApp app, SingleInstanceOptions options) {
        Record(DesktopAppStep.SingleInstance);
        return new SingleInstanceNegotiation(Outcome, "逾時訊息");
    }

    public void ShowMessage(string message) {
        Messages.Add(message);
    }

    public void Shutdown(int exitCode) {
        ShutdownCodes.Add(exitCode);
    }

    public async Task<bool> RunStartupGuardAsync(Func<CancellationToken, Task> startup, StartupGuardOptions options) {
        Record(DesktopAppStep.StartupGuard);
        await startup(CancellationToken.None);
        return GuardResult;
    }

    public void BuildHost(DesktopApp app) {
        Record(DesktopAppStep.BuildHost);
        HostBuilt = true;
    }

    public void ObserveHostStopping(Action onStopping) {
    }

    public IDisposable? AttachExceptionHandler(GlobalExceptionOptions options, DesktopApp app) {
        Record(DesktopAppStep.ExceptionHandler);
        return null;
    }

    public void AdoptExceptionHandler(IDisposable? handler) {
    }

    public Task StartHostAsync(CancellationToken cancellationToken) {
        Record(DesktopAppStep.StartHost);
        return Task.CompletedTask;
    }

    public void CreateMainWindow(DesktopApp app, bool attachHostToExceptionHandler) {
        Record(DesktopAppStep.MainWindow);
        AttachHostToExceptionHandler = attachHostToExceptionHandler;
    }

    public Task<IDisposable?> AttachWindowPlacementAsync(DesktopApp app, WindowPlacementOptions options, CancellationToken cancellationToken) {
        Record(DesktopAppStep.WindowPlacement);
        return Task.FromResult<IDisposable?>(null);
    }

    public void AdoptWindowPlacement(IDisposable? tracker) {
    }

    public void PresentInitially(DesktopApp app, bool startMinimized) {
        Record(DesktopAppStep.InitialPresentation);
        PresentedStartMinimized = startMinimized;
    }

    public void ShowWindow(DesktopApp app) {
        Record(DesktopAppStep.InitialPresentation);
        ShownPlainly = true;
    }

    public void SubscribeActivation(DesktopApp app, Action<ActivationRequestedEventArgs> handler) {
        Record(DesktopAppStep.Activation);
        ActivationHandler = handler;
    }

    public void RestoreWindow(DesktopApp app) {
        RestoreCount++;
    }

    // 不記入 Steps，改記錄每次呼叫當下的步驟快照。
    public List<DesktopAppStep[]> PresentationSignals { get; } = [];

    public void WritePresentationSignal(DesktopApp app) {
        PresentationSignals.Add([.. Steps]);
    }

    public void StartUpdateService() {
        Record(DesktopAppStep.StartUpdateService);
    }

    public bool CaptureUpdateService() {
        Record(DesktopAppStep.CaptureUpdateService);
        return UpdateServiceRegistered;
    }

    public void StopHost() {
        Record(DesktopAppStep.StopHost);
    }

    public void DisposeExceptionHandler() {
        Record(DesktopAppStep.DisposeExceptionHandler);
    }

    public void ReleaseWindow() {
        Record(DesktopAppStep.ReleaseWindow);
    }

    public void DisposeHost() {
        Record(DesktopAppStep.DisposeHost);
    }

    public void DisposeSingleInstance() {
        Record(DesktopAppStep.DisposeSingleInstance);
    }

    public void ApplyUpdateOnExit() {
        Record(DesktopAppStep.ApplyUpdateOnExit);
    }

    public void RequestExit(DesktopApp app) {
        ExitRequests++;
    }

    public void LogFailure(DesktopAppStep step, Exception exception) {
        Failures.Add((step, exception));
    }
}
