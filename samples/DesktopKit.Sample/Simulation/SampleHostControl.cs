using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Sample.Simulation;

/// <summary>
/// 關閉作業的模擬模式。
/// </summary>
public enum SampleShutdownMode {
    /// <summary>
    /// 約 1 秒後正常完成。
    /// </summary>
    Normal,

    /// <summary>
    /// 約半秒後失敗。
    /// </summary>
    Fail,

    /// <summary>
    /// 一直不完成，直到逾時。
    /// </summary>
    Hang
}

/// <summary>
/// 保存示範頁可調整的宿主設定，並提供示範頁呼叫宿主功能的委派，由 <c>App</c> 與 <c>MainWindow</c> 設定。
/// </summary>
public sealed class SampleHostControl {
    private static readonly TimeSpan LongOperationDuration = TimeSpan.FromSeconds(10);

    private readonly IPromptService prompts;
    private readonly IOperationTracker operationTracker;
    private volatile CloseBehavior closeBehavior = CloseBehavior.Exit;
    private volatile SampleShutdownMode shutdownMode = SampleShutdownMode.Normal;
    private volatile string? lastConfirmResult;
    private volatile IReadOnlyList<string> lastActivationArguments = [];
    private volatile bool lastActivationTruncated;

    /// <summary>
    /// 初始化 <see cref="SampleHostControl" /> 類別的新執行個體。
    /// </summary>
    /// <param name="prompts">顯示確認對話框的服務。</param>
    /// <param name="operationTracker">登記具名作業的追蹤器，由忙碌狀態協調器實作。</param>
    public SampleHostControl(IPromptService prompts, IOperationTracker operationTracker) {
        ArgumentNullException.ThrowIfNull(prompts);
        ArgumentNullException.ThrowIfNull(operationTracker);

        this.prompts = prompts;
        this.operationTracker = operationTracker;
    }

    /// <summary>
    /// 在設定或結果改變時發生。
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>
    /// 取得或設定按下視窗關閉鈕時的行為。
    /// </summary>
    public CloseBehavior CloseBehavior {
        get => closeBehavior;
        set {
            closeBehavior = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 取得或設定關閉作業的模擬模式。
    /// </summary>
    public SampleShutdownMode ShutdownMode {
        get => shutdownMode;
        set {
            shutdownMode = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 取得最近一次收到的啟動參數。
    /// </summary>
    public IReadOnlyList<string> LastActivationArguments => lastActivationArguments;

    /// <summary>
    /// 取得最近一次收到的啟動參數是否因超過上限而被截斷。
    /// </summary>
    public bool LastActivationTruncated => lastActivationTruncated;

    /// <summary>
    /// 取得最近一次確認對話框的結果文字。
    /// </summary>
    public string? LastConfirmResult => lastConfirmResult;

    /// <summary>
    /// 取得或設定要求重建 WebView 的委派。
    /// </summary>
    public Action? RebuildWebView { get; set; }

    /// <summary>
    /// 取得或設定略過防抖時間、立即要求重建 WebView 的委派。
    /// </summary>
    public Action? RebuildWebViewNow { get; set; }

    /// <summary>
    /// 取得或設定導覽到指定路由的委派。
    /// </summary>
    public Func<string, Task<bool>>? NavigateTo { get; set; }

    /// <summary>
    /// 取得或設定顯示系統匣通知的委派。
    /// </summary>
    public Action? ShowTrayBalloon { get; set; }

    /// <summary>
    /// 取得或設定擲出未處理例外的委派。
    /// </summary>
    public Action? ThrowUnhandled { get; set; }

    /// <summary>
    /// 依目前的模擬模式執行關閉前的作業。
    /// </summary>
    /// <param name="cancellationToken">逾時時取消的權杖。</param>
    /// <returns>表示作業的工作。</returns>
    public async Task ShutdownAsync(CancellationToken cancellationToken) {
        switch (shutdownMode) {
            case SampleShutdownMode.Fail:
                await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
                throw new InvalidOperationException("示範用的關閉作業失敗。");
            case SampleShutdownMode.Hang:
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                break;
            default:
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                break;
        }
    }

    /// <summary>
    /// 記錄最近一次收到的啟動參數，供示範頁顯示。
    /// </summary>
    /// <param name="arguments">收到的參數。</param>
    /// <param name="isTruncated">傳遞時是否因超過上限而被截斷。</param>
    public void SetLastActivation(IReadOnlyList<string> arguments, bool isTruncated) {
        ArgumentNullException.ThrowIfNull(arguments);

        lastActivationArguments = arguments;
        lastActivationTruncated = isTruncated;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 在協調器以名稱登記一個持續 10 秒的作業，示範重建與關閉都會等待進行中的作業。
    /// </summary>
    /// <returns>表示作業的工作。</returns>
    public async Task StartLongOperationAsync() {
        try {
            await using ITrackedOperation operation = await operationTracker.BeginTrackedOperationAsync("示範作業（10 秒）");
            await Task.Delay(LongOperationDuration, operation.CancellationToken);
        } catch (OperationCanceledException) {
            // 關閉流程已停止接受新作業，或進行中的作業被取消，示範作業隨之結束。
        }
    }

    /// <summary>
    /// 顯示確認對話框，並在 2 秒後要求重建 WebView（加上防抖約 3 秒後重建），示範重建時等待中的對話框會回傳 <see langword="false" />。
    /// 結果保存在 <see cref="LastConfirmResult" />，重建後的新畫面可以讀到。
    /// </summary>
    /// <returns>表示作業的工作。</returns>
    public async Task ConfirmThenRebuildAsync() {
        lastConfirmResult = null;
        _ = Task.Run(async () => {
            await Task.Delay(TimeSpan.FromSeconds(2));
            RebuildWebView?.Invoke();
        });

        bool confirmed = await prompts.ConfirmAsync("重建示範", "這個對話框會在 3 秒後因為畫面重建而關閉。", new ConfirmOptions {
            ConfirmText = "確定",
            CancelText = "取消"
        });
        lastConfirmResult = confirmed ? "你選擇了確定。" : "對話框已被關閉。";
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
