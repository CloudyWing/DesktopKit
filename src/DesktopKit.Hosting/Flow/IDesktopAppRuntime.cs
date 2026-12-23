using System.Windows;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 封裝 WPF 靜態 API、Velopack 與 Generic Host 的執行層，讓啟動與關閉流程可以不依賴實際視窗測試。
/// 執行層持有它建立的資源，並在建立物件時更新 <see cref="DesktopApp" /> 的對應屬性。
/// </summary>
internal interface IDesktopAppRuntime {
    /// <summary>
    /// 取得 WPF 的 <see cref="System.Windows.Application" />。
    /// </summary>
    Application Application { get; }

    /// <summary>
    /// 取得一個值，用以指出 Generic Host 是否已建立。
    /// </summary>
    bool IsHostBuilt { get; }

    /// <summary>
    /// 取得目前程序的套件身分。
    /// </summary>
    IPackageIdentity PackageIdentity { get; }

    /// <summary>
    /// 偵測目前程序是否由 MSIX 的 StartupTask 啟動。啟用資訊只在第一次呼叫時有效，呼叫端必須快取結果。
    /// </summary>
    bool DetectStartupTaskActivation();

    void RunVelopack(VelopackStepOptions options);

    bool EnsureWebView2Runtime(WebView2RuntimeOptions options);

    void ApplyWorkingDirectory(WorkingDirectoryOptions options);

    PreviousProcessWaitResult WaitForPreviousProcess(int processId, TimeSpan timeout);

    void PrepareRenderFailureRecovery(DesktopApp app, RenderFailureRecoveryOptions options);

    void RequestRenderFailureRestart(RenderFailureTrigger trigger);

    void StartRenderFailureMonitoring(DesktopApp app, string startMinimizedArgument);

    void StopRenderFailureMonitoring();

    SingleInstanceNegotiation NegotiateSingleInstance(DesktopApp app, SingleInstanceOptions options);

    void ShowMessage(string message);

    void Shutdown(int exitCode);

    Task<bool> RunStartupGuardAsync(Func<CancellationToken, Task> startup, StartupGuardOptions options);

    void BuildHost(DesktopApp app);

    void ObserveHostStopping(Action onStopping);

    IDisposable? AttachExceptionHandler(GlobalExceptionOptions options, DesktopApp app);

    void AdoptExceptionHandler(IDisposable? handler);

    Task StartHostAsync(CancellationToken cancellationToken);

    void CreateMainWindow(DesktopApp app, bool attachHostToExceptionHandler);

    Task<IDisposable?> AttachWindowPlacementAsync(DesktopApp app, WindowPlacementOptions options, CancellationToken cancellationToken);

    void AdoptWindowPlacement(IDisposable? tracker);

    void PresentInitially(DesktopApp app, bool startMinimized);

    void ShowWindow(DesktopApp app);

    void SubscribeActivation(DesktopApp app, Action<ActivationRequestedEventArgs> handler);

    void RestoreWindow(DesktopApp app);

    /// <summary>
    /// 依主視窗目前的狀態寫入初次顯示完成訊號檔；啟動完成標記未啟用時不寫任何檔案，寫入失敗時只寫入記錄。
    /// </summary>
    void WritePresentationSignal(DesktopApp app);

    /// <summary>
    /// 啟動容器中的更新服務；沒有更新服務時略過，失敗時只寫入記錄，不擲出例外。
    /// </summary>
    void StartUpdateService();

    bool CaptureUpdateService();

    void StopHost();

    void DisposeExceptionHandler();

    void ReleaseWindow();

    void DisposeHost();

    void DisposeSingleInstance();

    void ApplyUpdateOnExit();

    void RequestExit(DesktopApp app);

    void LogFailure(DesktopAppStep step, Exception exception);
}

/// <summary>
/// 單一執行個體協商的結果。
/// </summary>
/// <param name="Outcome">協商結果。</param>
/// <param name="TimedOutMessage">協商逾時時要顯示給使用者的訊息。</param>
internal readonly record struct SingleInstanceNegotiation(SingleInstanceOutcome Outcome, string? TimedOutMessage);
