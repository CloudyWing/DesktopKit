namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 依 X1 至 X8 的順序執行關閉流程，每一步隔離例外，並處理 Generic Host 停止時對關閉流程的轉送。
/// </summary>
internal sealed class DesktopAppShutdownFlow {
    private readonly DesktopApp app;
    private readonly DesktopAppOptions options;
    private readonly IDesktopAppRuntime runtime;
    private int isExiting;
    private int exitRequested;

    internal DesktopAppShutdownFlow(DesktopApp app, IDesktopAppRuntime runtime) {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(runtime);

        this.app = app;
        this.runtime = runtime;
        options = app.Options;
    }

    // 可由任何執行緒讀取，供繪圖失效換手判定結束狀態。
    internal bool IsExiting => Volatile.Read(ref isExiting) != 0;

    internal bool IsExitRequested => Volatile.Read(ref exitRequested) != 0;

    internal void Run() {
        Volatile.Write(ref isExiting, 1);

        // 停止監看與換手，使關閉流程阻塞 UI 執行緒期間不被誤判為卡死。
        Isolate(DesktopAppStep.StopRenderFailureMonitoring, runtime.StopRenderFailureMonitoring);

        bool hostBuilt = runtime.IsHostBuilt;

        // 釋放容器後無法解析服務，必須先取得。
        bool hasUpdateService = false;
        if (hostBuilt) {
            hasUpdateService = Isolate(DesktopAppStep.CaptureUpdateService, runtime.CaptureUpdateService);
        }

        if (hostBuilt) {
            Isolate(DesktopAppStep.StopHost, runtime.StopHost);
        }

        Isolate(DesktopAppStep.DisposeExceptionHandler, runtime.DisposeExceptionHandler);
        Isolate(DesktopAppStep.Exiting, () => options.OnExiting?.Invoke(app));
        Isolate(DesktopAppStep.ReleaseWindow, runtime.ReleaseWindow);

        if (hostBuilt) {
            Isolate(DesktopAppStep.DisposeHost, runtime.DisposeHost);
        }

        Isolate(DesktopAppStep.DisposeSingleInstance, runtime.DisposeSingleInstance);

        // 關閉時套用必須是最後一步。
        if (hostBuilt && hasUpdateService && options.ApplyUpdateOnExit) {
            Isolate(DesktopAppStep.ApplyUpdateOnExit, runtime.ApplyUpdateOnExit);
        }
    }

    // Generic Host 在 StopHost 之前開始停止（例如背景服務失敗）時，轉為 App 自己的結束流程；
    // 結束流程已開始時不再轉送。
    internal void OnApplicationStopping() {
        if (Volatile.Read(ref isExiting) != 0) {
            return;
        }

        if (Interlocked.Exchange(ref exitRequested, 1) != 0) {
            return;
        }

        try {
            runtime.RequestExit(app);
        } catch (Exception exception) {
            runtime.LogFailure(DesktopAppStep.StopHost, exception);
        }
    }

    private void Isolate(DesktopAppStep step, Action action) {
        try {
            action();
        } catch (Exception exception) {
            TryLog(step, exception);
        }
    }

    private bool Isolate(DesktopAppStep step, Func<bool> function) {
        try {
            return function();
        } catch (Exception exception) {
            TryLog(step, exception);
            return false;
        }
    }

    private void TryLog(DesktopAppStep step, Exception exception) {
        try {
            runtime.LogFailure(step, exception);
        } catch (Exception) {
            // 記錄器無法使用時忽略，不影響後續步驟。
        }
    }
}
