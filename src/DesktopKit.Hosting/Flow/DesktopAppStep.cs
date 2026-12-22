namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 啟動與關閉流程的步驟，值依步驟表與關閉流程命名，供流程測試記錄呼叫順序。
/// </summary>
internal enum DesktopAppStep {
    Velopack,
    WebView2Runtime,
    WorkingDirectory,
    PreviousProcessWait,
    RenderFailureRecovery,
    SingleInstance,
    StartupGuard,
    BeforeServices,
    BuildHost,
    ExceptionHandler,
    StartHost,
    MainWindow,
    MainWindowCreated,
    WindowPlacement,
    InitialPresentation,
    RenderFailureMonitoring,
    Activation,
    Started,
    StartUpdateService,
    StopRenderFailureMonitoring,
    CaptureUpdateService,
    StopHost,
    DisposeExceptionHandler,
    Exiting,
    ReleaseWindow,
    DisposeHost,
    DisposeSingleInstance,
    ApplyUpdateOnExit
}
