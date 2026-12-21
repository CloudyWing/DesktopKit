using System.Diagnostics;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 繪圖執行緒失效後的換手流程：等待進行中的作業、啟動新程序、結束目前程序；例外路徑與卡死路徑共用，整個程序生命週期只執行一次。
/// </summary>
/// <remarks>
/// <para>
/// 繪圖執行緒失效後，WPF 的合成分區停止處理所有批次，同一程序內沒有重建管道，只能換新程序。
/// 流程在專屬背景執行緒執行，不存取 <c>Dispatcher</c>、視窗或任何 UI 物件，因此 UI 執行緒卡死時仍可完成。
/// 結束目前程序使用 <see cref="Process.Kill()" />，不經過 WPF 的關閉流程，因為卡死時 UI 執行緒無法執行它。
/// </para>
/// <para>
/// 新程序的參數帶有舊程序識別碼，新程序須先等舊程序結束才做單一執行個體協商，否則舊程序仍會回應啟用管道。
/// </para>
/// </remarks>
internal sealed class RenderFailureRecovery {
    internal static readonly TimeSpan ExitingGraceTimeout = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private readonly TimeSpan activeOperationsTimeout;
    private readonly int maxRestarts;
    private readonly TimeSpan restartWindow;
    private readonly ILogger logger;
    private readonly IReadOnlyList<string> originalArguments;
    private readonly string? processPath;
    private readonly int processId;
    private readonly string workingDirectory;
    private readonly RenderFailureRestartHistory history;
    private readonly Func<RenderFailureShutdownState> getShutdownState;
    private readonly Func<bool?> isHiddenOrMinimized;
    private readonly Func<string> getStartMinimizedArgument;
    private readonly Func<DateTimeOffset> now;
    private readonly Action<TimeSpan> sleep;
    private readonly Func<string, IReadOnlyList<string>, string, int> startProcess;
    private readonly Action terminateCurrentProcess;
    private volatile IBusyCoordinator? busyCoordinator;
    private int started;
    private int disarmed;

    /// <summary>
    /// 初始化換手流程。
    /// </summary>
    /// <param name="options">換手選項，建構時複製數值，不保留參考。</param>
    /// <param name="logger">記錄器。</param>
    /// <param name="originalArguments">已剔除重啟參數的命令列參數。</param>
    /// <param name="processPath">目前程序的執行檔路徑；為 <see langword="null" /> 時無法啟動新程序，只結束目前程序。</param>
    /// <param name="processId">目前程序的識別碼。</param>
    /// <param name="workingDirectory">新程序的工作目錄。</param>
    /// <param name="history">換手紀錄。</param>
    /// <param name="getShutdownState">取得目前的結束狀態，必須可由背景執行緒呼叫。</param>
    /// <param name="isHiddenOrMinimized">取得主視窗最後已知狀態是否為隱藏或最小化，尚未追蹤時回傳 <see langword="null" />，必須可由背景執行緒呼叫。</param>
    /// <param name="getStartMinimizedArgument">取得啟動最小化參數的名稱。</param>
    /// <param name="now">取得目前時間。</param>
    /// <param name="sleep">等待指定時間。</param>
    /// <param name="startProcess">啟動新程序，參數為執行檔、命令列參數與工作目錄，回傳新程序的識別碼。</param>
    /// <param name="terminateCurrentProcess">結束目前程序。</param>
    /// <exception cref="ArgumentNullException">必要的參數為 <see langword="null" />。</exception>
    internal RenderFailureRecovery(
        RenderFailureRecoveryOptions options,
        ILogger logger,
        IReadOnlyList<string> originalArguments,
        string? processPath,
        int processId,
        string workingDirectory,
        RenderFailureRestartHistory history,
        Func<RenderFailureShutdownState> getShutdownState,
        Func<bool?> isHiddenOrMinimized,
        Func<string> getStartMinimizedArgument,
        Func<DateTimeOffset> now,
        Action<TimeSpan> sleep,
        Func<string, IReadOnlyList<string>, string, int> startProcess,
        Action terminateCurrentProcess
    ) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(originalArguments);
        ArgumentNullException.ThrowIfNull(workingDirectory);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(getShutdownState);
        ArgumentNullException.ThrowIfNull(isHiddenOrMinimized);
        ArgumentNullException.ThrowIfNull(getStartMinimizedArgument);
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(sleep);
        ArgumentNullException.ThrowIfNull(startProcess);
        ArgumentNullException.ThrowIfNull(terminateCurrentProcess);

        activeOperationsTimeout = options.ActiveOperationsTimeout;
        maxRestarts = options.MaxRestarts;
        restartWindow = options.RestartWindow;
        this.logger = logger;
        this.originalArguments = [.. originalArguments];
        this.processPath = processPath;
        this.processId = processId;
        this.workingDirectory = workingDirectory;
        this.history = history;
        this.getShutdownState = getShutdownState;
        this.isHiddenOrMinimized = isHiddenOrMinimized;
        this.getStartMinimizedArgument = getStartMinimizedArgument;
        this.now = now;
        this.sleep = sleep;
        this.startProcess = startProcess;
        this.terminateCurrentProcess = terminateCurrentProcess;
    }

    /// <summary>
    /// 取得換手流程是否已經開始。
    /// </summary>
    internal bool HasStarted => Volatile.Read(ref started) != 0;

    /// <summary>
    /// 預設的啟動新程序方式：以 <see cref="ProcessStartInfo" /> 啟動，子程序繼承目前的環境變數。
    /// </summary>
    /// <param name="fileName">執行檔路徑。</param>
    /// <param name="arguments">命令列參數，逐一加入 <see cref="ProcessStartInfo.ArgumentList" />。</param>
    /// <param name="workingDirectory">新程序的工作目錄。</param>
    /// <returns>新程序的識別碼。</returns>
    /// <exception cref="InvalidOperationException">程序沒有啟動。</exception>
    internal static int StartProcess(string fileName, IReadOnlyList<string> arguments, string workingDirectory) {
        ProcessStartInfo startInfo = new(fileName) { UseShellExecute = false, WorkingDirectory = workingDirectory };
        foreach (string argument in arguments) {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("新程序沒有啟動。");
        return process.Id;
    }

    /// <summary>
    /// 預設的結束目前程序方式：直接終止，不經過關閉流程。
    /// </summary>
    internal static void TerminateCurrentProcess() {
        using Process self = Process.GetCurrentProcess();
        self.Kill();
    }

    /// <summary>
    /// 設定換手前要等待作業結束的忙碌協調器。
    /// </summary>
    /// <param name="coordinator">忙碌協調器；為 <see langword="null" /> 時不等待。</param>
    internal void SetBusyCoordinator(IBusyCoordinator? coordinator) {
        busyCoordinator = coordinator;
    }

    /// <summary>
    /// 停止接受換手要求：之後的 <see cref="RequestRestart" /> 不做事。
    /// </summary>
    internal void Disarm() {
        Volatile.Write(ref disarmed, 1);
    }

    /// <summary>
    /// 在專屬背景執行緒要求換手；已停止接受或已經開始時不做事。可由任何執行緒呼叫。
    /// </summary>
    /// <param name="trigger">換手來源。</param>
    internal void RequestRestart(RenderFailureTrigger trigger) {
        if (Volatile.Read(ref disarmed) != 0 || HasStarted) {
            return;
        }

        Thread worker = new(() => Restart(trigger)) {
            IsBackground = true,
            Name = "DesktopKit.RenderFailureRecovery"
        };
        worker.Start();
    }

    /// <summary>
    /// 在目前執行緒同步執行換手流程，同一個執行個體只會執行一次。
    /// </summary>
    /// <param name="trigger">換手來源。</param>
    /// <returns>本次呼叫執行了流程時為 <see langword="true" />；先前已經開始過時為 <see langword="false" />。</returns>
    internal bool Restart(RenderFailureTrigger trigger) {
        if (Interlocked.Exchange(ref started, 1) != 0) {
            return false;
        }

        RenderFailureLog.RestartStarted(logger, trigger);

        bool terminate = true;
        try {
            terminate = RunSteps(trigger);
        } catch (Exception exception) {
            // 流程自身失敗時仍結束目前程序，避免失效的程序留在原地沒有任何畫面。
            RenderFailureLog.NewProcessFailed(logger, exception);
        }

        if (terminate) {
            terminateCurrentProcess();
        }

        return true;
    }

    // 回傳是否需要由這裡結束目前程序。
    private bool RunSteps(RenderFailureTrigger trigger) {
        WaitForActiveOperations();

        switch (getShutdownState()) {
            case RenderFailureShutdownState.Exiting:
                // 讓關閉流程自行結束程序，以保留「關閉時套用」的更新；關閉流程自己卡住時，靠這個上限結束程序。
                RenderFailureLog.ShutdownInProgress(logger);
                WaitForShutdown();
                return true;
            case RenderFailureShutdownState.ExitRequested:
                // 使用者要求結束時啟動新程序會使要結束的程式重新出現；不計入換手次數。
                RenderFailureLog.ExitRequested(logger);
                return true;
        }

        DateTimeOffset current = now();
        IReadOnlyList<DateTimeOffset> recent = history.LoadRecent(current, restartWindow);
        if (recent.Count >= maxRestarts) {
            RenderFailureLog.RestartLimitReached(logger, recent.Count, restartWindow);
            return true;
        }

        history.Save(recent, current);
        StartNewProcess(trigger);
        return true;
    }

    private void StartNewProcess(RenderFailureTrigger trigger) {
        string startMinimizedArgument = getStartMinimizedArgument();
        bool startMinimized = isHiddenOrMinimized()
            ?? StartMinimized.IsRequested(originalArguments, new StartMinimizedOptions { Argument = startMinimizedArgument });
        IReadOnlyList<string> arguments = RenderFailureRestartArguments.Build(
            originalArguments,
            processId,
            trigger,
            startMinimized,
            startMinimizedArgument
        );

        try {
            if (processPath is null) {
                throw new InvalidOperationException("無法取得目前程序的執行檔路徑。");
            }

            int newProcessId = startProcess(processPath, arguments, workingDirectory);
            RenderFailureLog.NewProcessStarted(logger, newProcessId);
        } catch (Exception exception) {
            // 新程序無法啟動時仍結束目前程序，避免失效的程序留在原地沒有任何畫面。
            RenderFailureLog.NewProcessFailed(logger, exception);
        }
    }

    // 卡死時需要回到 UI 同步內容的作業可能永遠不會結束，逾時後仍繼續換手。
    private void WaitForActiveOperations() {
        IBusyCoordinator? coordinator = busyCoordinator;
        if (coordinator is null) {
            return;
        }

        TimeSpan waited = TimeSpan.Zero;
        while (IsBusy(coordinator)) {
            if (waited >= activeOperationsTimeout) {
                RenderFailureLog.ActiveOperationsTimedOut(logger, activeOperationsTimeout);
                return;
            }

            TimeSpan step = TimeSpan.FromTicks(Math.Min(PollInterval.Ticks, (activeOperationsTimeout - waited).Ticks));
            sleep(step);
            waited += step;
        }
    }

    private void WaitForShutdown() {
        for (TimeSpan waited = TimeSpan.Zero; waited < ExitingGraceTimeout; waited += PollInterval) {
            sleep(PollInterval);
        }
    }

    private static bool IsBusy(IBusyCoordinator coordinator) {
        try {
            return coordinator.IsBusy;
        } catch (Exception) {
            // 查詢失敗視為不忙碌，不因此延後換手。
            return false;
        }
    }
}
