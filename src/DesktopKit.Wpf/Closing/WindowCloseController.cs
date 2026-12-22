using System.ComponentModel;
using System.Windows;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 接管視窗的關閉流程：依設定結束程式或縮到系統匣，真正結束前執行 App 提供的非同步關閉作業。
/// </summary>
/// <remarks>
/// 與更新的關係：<see cref="WindowCloseOptions.ShutdownAsync" /> 是視窗關閉前的 App 作業（停止接受新作業、等待進行中作業、停止背景服務），
/// 不是更新「關閉時套用」的位置。後者必須在 <c>Application.OnExit</c> 釋放服務容器之後呼叫，兩者時點不同。
/// 關閉流程進行中，同一個視窗上的 <see cref="BlazorWebViewHost" /> 會延後重建，不需要 App 另外設定忙碌判斷。
/// 設定 <see cref="WindowCloseOptions.BusyCoordinator" /> 後，關閉流程會先停止接受新作業並等待進行中的作業結束，再執行
/// <see cref="WindowCloseOptions.ShutdownAsync" />；逾時或失敗時恢復接受新作業，再還原視窗，使用者可以再試一次。
/// </remarks>
public sealed partial class WindowCloseController : IDisposable {
    private readonly Window window;
    private readonly CloseCoordinator coordinator;
    private readonly ILogger<WindowCloseController> logger;
    private bool isDisposed;

    /// <summary>
    /// 初始化 <see cref="WindowCloseController" /> 類別的新執行個體並訂閱視窗的 <c>Closing</c> 事件。
    /// </summary>
    /// <param name="window">要接管關閉流程的視窗。</param>
    /// <param name="options">關閉流程選項。</param>
    /// <param name="tray">縮到系統匣時使用的系統匣圖示；為 <see langword="null" /> 時，行為為縮到系統匣會讓視窗保持開啟並提示。</param>
    /// <param name="logger">記錄器。</param>
    /// <exception cref="ArgumentNullException"><paramref name="window" /> 或 <paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options" /> 的 <see cref="WindowCloseOptions.ShutdownTimeout" /> 不大於零。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的提示文字或 <see cref="WindowCloseOptions.NoticeTitle" /> 為空白。</exception>
    public WindowCloseController(
        Window window,
        WindowCloseOptions options,
        TrayIconService? tray = null,
        ILogger<WindowCloseController>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(options);

        this.window = window;
        this.logger = logger ?? NullLogger<WindowCloseController>.Instance;
        coordinator = new CloseCoordinator(
            new WindowCloseSurface(window),
            tray is null ? null : tray.TryShow,
            options,
            TimeProvider.System,
            this.logger
        );
        CloseStateRegistry.Register(window, coordinator);
        window.Closing += OnWindowClosing;
    }

    /// <summary>
    /// 取得一個值，用以指出使用者是否已要求結束（<see cref="RequestExit" />），或關閉流程是否進行中。
    /// </summary>
    /// <value>
    /// 已呼叫 <see cref="RequestExit" />、關閉前的非同步作業正在執行，或視窗已被放行即將關閉時為 <see langword="true" />；
    /// 關閉作業逾時或失敗而還原視窗後恢復為 <see langword="false" />。可由任何執行緒讀取。
    /// </value>
    public bool IsExitInProgress => coordinator.IsExitRequestedOrClosing;

    /// <summary>
    /// 要求真正結束程式：略過縮到系統匣，直接走結束流程（含關閉前的非同步作業）。供系統匣的「結束」選項使用。
    /// 可由任何執行緒呼叫。
    /// </summary>
    public void RequestExit() {
        if (isDisposed) {
            return;
        }

        coordinator.RequestExit();
    }

    /// <summary>
    /// 取消 <c>Closing</c> 事件的訂閱。
    /// </summary>
    public void Dispose() {
        if (isDisposed) {
            return;
        }

        isDisposed = true;
        window.Closing -= OnWindowClosing;
        CloseStateRegistry.Unregister(window, coordinator);
    }

    // 必須在第一個 await 之前就設定 e.Cancel；本處理常式是同步的，非同步作業由狀態機內部啟動。
    private void OnWindowClosing(object? sender, CancelEventArgs e) {
        try {
            e.Cancel = coordinator.OnClosing() != ClosingAction.AllowClose;
        } catch (Exception exception) {
            // 狀態機本身出錯時放行關閉，不讓使用者被困在關不掉的視窗。
            LogClosingFailed(exception);
            e.Cancel = false;
        }
    }

    [LoggerMessage(EventId = 4408, Level = LogLevel.Error, Message = "處理視窗關閉時擲出例外，放行關閉。")]
    private partial void LogClosingFailed(Exception exception);
}
