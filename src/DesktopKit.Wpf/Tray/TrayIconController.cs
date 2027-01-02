using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣圖示的控制邏輯：延遲建立、顯示與隱藏、氣泡通知與事件轉發。所有操作都經 <see cref="IUiDispatcher" /> 切到 UI 執行緒，
/// 狀態只在 UI 執行緒更新，因此不需要鎖；例外是 UI 執行緒停止後的 <see cref="Dispose" />，由呼叫端執行緒標記已釋放並更新 <see cref="IsVisible" />。
/// </summary>
internal sealed partial class TrayIconController : IDisposable {
    internal const int BalloonTimeoutMilliseconds = 5000;

    private readonly TrayIconOptions options;
    private readonly ITrayIconAdapter adapter;
    private readonly IUiDispatcher dispatcher;
    private readonly ILogger logger;
    private bool isCreated;
    private int isDisposeRequested;
    private volatile bool isDisposed;
    private volatile bool isVisible;
    private string? balloonData;
    private bool isBalloonTagged;
    private bool isMenuOpen;
    private string toolTip;
    private string? appliedToolTip;

    internal TrayIconController(
        TrayIconOptions options,
        ITrayIconAdapter adapter,
        IUiDispatcher dispatcher,
        ILogger logger
    ) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(logger);

        this.options = options;
        this.adapter = adapter;
        this.dispatcher = dispatcher;
        this.logger = logger;
        toolTip = TrayToolTipText.Truncate(options.ToolTip);
        adapter.OpenRequested += OnAdapterOpenRequested;
        adapter.MenuRequested += OnAdapterMenuRequested;
        adapter.BalloonClicked += OnAdapterBalloonClicked;
    }

    internal event EventHandler? OpenRequested;

    internal event EventHandler? ExitRequested;

    internal event EventHandler? BalloonClicked;

    internal event EventHandler<TrayBalloonActivatedEventArgs>? BalloonActivated;

    internal bool IsVisible => isVisible;

    internal bool TryShow() {
        return InvokeOrFalse(() => {
            if (isDisposed) {
                return false;
            }

            try {
                if (!isCreated) {
                    adapter.Create(toolTip, options.IconUri);
                    isCreated = true;
                    appliedToolTip = toolTip;
                } else {
                    // 先前套用失敗的提示文字在這裡重試。
                    TryApplyToolTip();
                }

                adapter.SetVisible(true);
                isVisible = true;
                return true;
            } catch (Exception exception) {
                // 建立或顯示失敗時狀態維持未顯示，下次呼叫會重試。
                LogShowFailed(exception);
                return false;
            }
        });
    }

    internal void SetToolTip(string toolTip) {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolTip);
        if (Volatile.Read(ref isDisposeRequested) != 0) {
            return;
        }

        InvokeIfRunning(() => {
            if (isDisposed) {
                return;
            }

            this.toolTip = TrayToolTipText.Truncate(toolTip);
            if (isCreated) {
                TryApplyToolTip();
            }
        });
    }

    internal void Hide() {
        InvokeIfRunning(() => {
            if (isDisposed || !isCreated) {
                return;
            }

            try {
                adapter.SetVisible(false);
                isVisible = false;
                ClearBalloonState();
            } catch (Exception exception) {
                LogHideFailed(exception);
            }
        });
    }

    internal bool TryShowBalloon(string title, string message, StatusKind kind) {
        return TryShowBalloon(title, message, kind, null, false);
    }

    // isTagged 為 true 表示氣泡由帶資料的多載顯示。NotifyIcon 同時只有一則氣泡，後一則取代前一則（不論前一則是否帶資料），
    // 因此只在顯示成功之後才記下資料；顯示失敗時前一則的狀態維持原樣。
    internal bool TryShowBalloon(string title, string message, StatusKind kind, string? data, bool isTagged) {
        return InvokeOrFalse(() => {
            if (isDisposed || !isVisible) {
                return false;
            }

            try {
                adapter.ShowBalloon(title, message, ToBalloonIcon(kind), BalloonTimeoutMilliseconds);
                balloonData = data;
                isBalloonTagged = isTagged;
                return true;
            } catch (Exception exception) {
                LogBalloonFailed(exception);
                return false;
            }
        });
    }

    public void Dispose() {
        // 先以原子操作攔下重複釋放：在切換到 UI 執行緒之前判斷，避免容器在執行緒集區再次釋放時，
        // 因 UI 執行緒正同步等待釋放完成而互相等待。
        if (Interlocked.Exchange(ref isDisposeRequested, 1) != 0) {
            return;
        }

        bool isReleased = InvokeOrFalse(() => {
            isDisposed = true;
            isVisible = false;
            ClearBalloonState();
            adapter.OpenRequested -= OnAdapterOpenRequested;
            adapter.MenuRequested -= OnAdapterMenuRequested;
            adapter.BalloonClicked -= OnAdapterBalloonClicked;
            try {
                adapter.Dispose();
            } catch (Exception exception) {
                LogDisposeFailed(exception);
            }

            return true;
        });
        if (!isReleased) {
            // 圖示資源只能由建立它的執行緒釋放，UI 執行緒已停止時只更新狀態，圖示在程序結束後可能殘留到滑鼠移過。
            // 建立圖示的執行緒在訊息迴圈結束後仍可直接呼叫成員，標記已釋放才不會再次顯示圖示。
            isDisposed = true;
            isVisible = false;
        }
    }

    private void InvokeIfRunning(Action action) {
        InvokeOrFalse(() => {
            action();
            return true;
        });
    }

    private bool InvokeOrFalse(Func<bool> function) {
        bool isStarted = false;
        try {
            return dispatcher.Invoke(() => {
                isStarted = true;
                return function();
            });
        } catch (OperationCanceledException) when (!isStarted && dispatcher.HasShutdownStarted) {
            // 只攔下因 Dispatcher 關閉而沒有執行的呼叫；不寫記錄，此時記錄器可能已經釋放。
            return false;
        }
    }

    private void TryApplyToolTip() {
        if (string.Equals(appliedToolTip, toolTip, StringComparison.Ordinal)) {
            return;
        }

        try {
            adapter.SetToolTip(toolTip);
            appliedToolTip = toolTip;
        } catch (Exception exception) {
            LogSetToolTipFailed(exception);
        }
    }

    private static TrayBalloonIcon ToBalloonIcon(StatusKind kind) {
        return kind switch {
            StatusKind.Warning => TrayBalloonIcon.Warning,
            StatusKind.Error => TrayBalloonIcon.Error,
            _ => TrayBalloonIcon.Info
        };
    }

    private void OnAdapterOpenRequested(object? sender, EventArgs e) {
        OpenRequested?.Invoke(this, e);
    }

    private void OnAdapterMenuRequested(object? sender, EventArgs e) {
        // 選單顯示期間（巢狀訊息迴圈）可能再收到右鍵，不重複開啟。
        if (isDisposed || isMenuOpen) {
            return;
        }

        isMenuOpen = true;
        try {
            // 掛鉤與點擊處理常式擲出的例外不攔截，交給 UI 執行緒的未處理例外路徑。
            options.MenuOpening?.Invoke();

            // 掛鉤內可能釋放了服務，此時不再顯示選單。
            if (isDisposed) {
                return;
            }

            TrayMenuLayout layout = TrayMenuLayout.Build(options.OpenText, options.ExitText, [.. options.MenuItems]);
            int selected;
            try {
                selected = adapter.ShowMenu(layout);
            } catch (Exception exception) {
                LogMenuFailed(exception);
                return;
            }

            // 選單顯示期間被釋放時，不分派點擊。
            if (isDisposed) {
                return;
            }

            TrayMenuCommand command = layout.Resolve(selected);
            switch (command.Kind) {
                case TrayMenuCommandKind.Open:
                    OpenRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case TrayMenuCommandKind.Exit:
                    ExitRequested?.Invoke(this, EventArgs.Empty);
                    break;
                case TrayMenuCommandKind.Item:
                    command.Item!.RaiseClick();
                    break;
            }
        } finally {
            isMenuOpen = false;
        }
    }

    private void OnAdapterBalloonClicked(object? sender, EventArgs e) {
        // 先取出並清空，點擊只會歸屬於最近一則氣泡一次；氣泡逾時或被關閉不會清空（轉接器沒有關閉事件）。
        string? data = balloonData;
        bool isTagged = isBalloonTagged;
        ClearBalloonState();

        BalloonClicked?.Invoke(this, e);
        BalloonActivated?.Invoke(this, new TrayBalloonActivatedEventArgs(data, isTagged));
    }

    private void ClearBalloonState() {
        balloonData = null;
        isBalloonTagged = false;
    }

    [LoggerMessage(EventId = 4301, Level = LogLevel.Warning, Message = "無法顯示系統匣圖示。")]
    private partial void LogShowFailed(Exception exception);

    [LoggerMessage(EventId = 4302, Level = LogLevel.Warning, Message = "無法隱藏系統匣圖示。")]
    private partial void LogHideFailed(Exception exception);

    [LoggerMessage(EventId = 4303, Level = LogLevel.Warning, Message = "無法顯示系統匣氣泡通知。")]
    private partial void LogBalloonFailed(Exception exception);

    [LoggerMessage(EventId = 4304, Level = LogLevel.Warning, Message = "釋放系統匣圖示時擲出例外。")]
    private partial void LogDisposeFailed(Exception exception);

    [LoggerMessage(EventId = 4305, Level = LogLevel.Warning, Message = "無法顯示系統匣選單。")]
    private partial void LogMenuFailed(Exception exception);

    [LoggerMessage(EventId = 4306, Level = LogLevel.Warning, Message = "無法更換系統匣圖示的提示文字。")]
    private partial void LogSetToolTipFailed(Exception exception);
}
