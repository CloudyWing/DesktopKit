using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 記住視窗的位置、大小與最大化狀態，下次啟動時還原。
/// </summary>
/// <remarks>
/// <para>
/// 座標全程使用實體像素的螢幕座標：儲存以外框（<c>GetWindowRect</c>）、還原以 <c>SetWindowPos</c>、可見範圍以螢幕工作區判定，
/// 不經過 WPF 裝置獨立單位的換算，因此顯示縮放改變後位置不會錯亂。儲存的 DPI 與螢幕 DPI 不同時，尺寸依比例縮放，位置不變。
/// </para>
/// <para>
/// 記憶的位置與所有螢幕都不相交，或標題列可被抓取的範圍不足（螢幕拔除、解析度或縮放改變）時，回到 App 宣告的預設位置。
/// 套用位置時 <c>WindowStartupLocation</c> 會被設為 <c>Manual</c>，否則 <c>CenterScreen</c> 等設定會覆蓋還原的位置。
/// 視窗第一次顯示就是最小化時，記憶的外框延後到第一次還原時套用。沒有記憶的位置或記憶的位置無法套用時，
/// 最小化啟動的視窗在第一次還原時依所在螢幕的工作區置中；App 以 <c>Manual</c> 宣告了明確的 <c>Left</c> 與 <c>Top</c> 時不置中。
/// 最小化狀態不儲存：最小化時保留進入最小化之前的最大化旗標。位置檔損毀時使用預設位置，之後第一次儲存覆寫；
/// 位置檔版本較新或無法遷移時本次執行不儲存。
/// </para>
/// <para>
/// 只涵蓋單一視窗；多視窗的 App 以不同的 <see cref="WindowPlacementOptions.FileName" /> 各建立一個追蹤器。
/// </para>
/// </remarks>
public sealed partial class WindowPlacementTracker : IDisposable {
    private static readonly TimeSpan CloseSaveTimeout = TimeSpan.FromSeconds(2);

    private readonly Window window;
    private readonly WindowPlacementPersistence persistence;
    private readonly WindowPlacementState state = new();
    private readonly WindowPlacementSaveScheduler scheduler;
    private readonly Func<PixelRect, MonitorInfo?> monitorFromRect;
    private readonly ILogger logger;
    private bool isDisposed;

    // 記憶的位置尚未套用前，視窗事件回報的是預設位置，不可覆蓋載入的記憶值。
    private bool isRestorePending;

    // 視窗以最小化狀態第一次顯示時，延後到第一次回到一般狀態才套用的外框。
    private PixelRect? deferredBounds;

    // 沒有可套用的記憶位置、視窗以最小化狀態第一次顯示時，WPF 不會依 WindowStartupLocation 置中，延後到第一次回到一般狀態時置中。
    private bool isCenterPending;

    private WindowPlacementTracker(
        Window window,
        WindowPlacementPersistence persistence,
        TimeSpan saveDelay,
        TimeProvider timeProvider,
        Func<PixelRect, MonitorInfo?> monitorFromRect,
        ILogger logger
    ) {
        this.window = window;
        this.persistence = persistence;
        this.monitorFromRect = monitorFromRect;
        this.logger = logger;
        scheduler = new WindowPlacementSaveScheduler(timeProvider, saveDelay, OnSaveDue);
    }

    /// <summary>
    /// 載入記憶的位置並附加到視窗。
    /// </summary>
    /// <remarks>
    /// 必須在視窗所屬的 UI 執行緒、第一次顯示（或 <c>StartMinimized.Present</c>）之前呼叫並等待。
    /// 載入失敗（檔案損毀、版本較新、I/O 失敗）不擲出，使用預設位置。
    /// </remarks>
    /// <param name="window">要記住位置的視窗。</param>
    /// <param name="store">原子檔案儲存。</param>
    /// <param name="options">選項；未傳入時使用預設值。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>追蹤器；App 結束時釋放，釋放時若有未儲存的變更會同步儲存一次（上限 2 秒）。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="window" /> 或 <paramref name="store" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的檔名為空白或絕對路徑。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options" /> 的延遲為負，或超過約 49.7 天。</exception>
    /// <exception cref="InvalidOperationException">不在視窗所屬的 UI 執行緒呼叫。</exception>
    public static Task<WindowPlacementTracker> AttachAsync(
        Window window,
        AtomicFileStore store,
        WindowPlacementOptions? options = null,
        ILogger<WindowPlacementTracker>? logger = null,
        CancellationToken cancellationToken = default
    ) {
        return AttachAsync(window, store, options, logger, TimeProvider.System, QueryMonitor, cancellationToken);
    }

    internal static async Task<WindowPlacementTracker> AttachAsync(
        Window window,
        AtomicFileStore store,
        WindowPlacementOptions? options,
        ILogger<WindowPlacementTracker>? logger,
        TimeProvider timeProvider,
        Func<PixelRect, MonitorInfo?> monitorFromRect,
        CancellationToken cancellationToken
    ) {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(store);

        if (!window.Dispatcher.CheckAccess()) {
            throw new InvalidOperationException("必須在視窗所屬的 UI 執行緒呼叫。");
        }

        options ??= new WindowPlacementOptions();
        options.Validate();
        ILogger resolvedLogger = (ILogger?)logger ?? NullLogger.Instance;

        WindowPlacementPersistence persistence = new(store, options.FileName, resolvedLogger);

        // 不加 ConfigureAwait(false)：續行必須回到 UI 執行緒才能訂閱視窗事件與操作視窗。
        WindowPlacementSettings? loaded = await persistence.LoadAsync(cancellationToken);

        WindowPlacementTracker tracker = new(window, persistence, options.SaveDelay, timeProvider, monitorFromRect, resolvedLogger);
        tracker.Start(loaded);
        return tracker;
    }

    /// <summary>
    /// 取消事件訂閱與計時器；有未儲存的變更時同步儲存一次，最多等待 2 秒（逾時只記錄，不擲出）。可重複呼叫。
    /// </summary>
    /// <remarks>
    /// 計時器在計時器執行緒觸發，釋放時已到期而仍在途中的回呼會回到 UI 執行緒，發現已釋放就放棄，不會重複儲存。
    /// </remarks>
    public void Dispose() {
        if (isDisposed) {
            return;
        }

        isDisposed = true;
        scheduler.Dispose();

        bool shouldSave = state.IsDirty && !persistence.IsSavingDisabled;
        WindowPlacementSettings snapshot = state.Snapshot();
        Unsubscribe();

        if (!shouldSave) {
            return;
        }

        // 以 Task.Run 避免 UI 同步內容死結；逾時放棄。
        try {
            if (!Task.Run(() => persistence.SaveAsync(snapshot, CancellationToken.None)).Wait(CloseSaveTimeout)) {
                LogSaveFailed(null);
            }
        } catch (Exception exception) {
            LogSaveFailed(exception);
        }
    }

    private static MonitorInfo? QueryMonitor(PixelRect probe) {
        NativeMethods.NativeRect rect = new() {
            Left = probe.X,
            Top = probe.Y,
            Right = (int)Math.Clamp(probe.Right, int.MinValue, int.MaxValue),
            Bottom = (int)Math.Clamp(probe.Bottom, int.MinValue, int.MaxValue)
        };
        nint monitor = NativeMethods.MonitorFromRect(ref rect, NativeMethods.MonitorDefaultToNull);
        if (monitor == 0) {
            return null;
        }

        NativeMethods.NativeMonitorInfo info = new() { Size = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.NativeMonitorInfo>() };
        if (!NativeMethods.GetMonitorInfo(monitor, ref info)) {
            return null;
        }

        int dpi = NativeMethods.GetDpiForMonitor(monitor, NativeMethods.MdtEffectiveDpi, out uint dpiX, out _) >= 0 ? (int)dpiX : 0;
        PixelRect workArea = new(
            info.Work.Left,
            info.Work.Top,
            info.Work.Right - info.Work.Left,
            info.Work.Bottom - info.Work.Top
        );
        return new MonitorInfo(workArea, dpi);
    }

    private void Start(WindowPlacementSettings? loaded) {
        state.Initialize(loaded);

        window.LocationChanged += OnBoundsChanged;
        window.SizeChanged += OnSizeChanged;
        window.StateChanged += OnStateChanged;
        window.Closed += OnClosed;

        if (loaded is null) {
            // 沒有記憶位置時不移動視窗，只處理最小化啟動：控制代碼尚未建立時，在 SourceInitialized 判定。
            if (new WindowInteropHelper(window).Handle == 0) {
                window.SourceInitialized += OnSourceInitializedWithoutMemory;
            } else {
                PrepareCenterOnRestore();
            }

            return;
        }

        isRestorePending = true;

        // 控制代碼尚未建立（視窗尚未顯示過）時，在 SourceInitialized 套用；已建立則立即套用。
        if (new WindowInteropHelper(window).Handle == 0) {
            window.SourceInitialized += OnSourceInitialized;
        } else {
            Apply(loaded);
        }
    }

    private void Unsubscribe() {
        window.LocationChanged -= OnBoundsChanged;
        window.SizeChanged -= OnSizeChanged;
        window.StateChanged -= OnStateChanged;
        window.Closed -= OnClosed;
        window.SourceInitialized -= OnSourceInitialized;
        window.SourceInitialized -= OnSourceInitializedWithoutMemory;
    }

    private void OnSourceInitialized(object? sender, EventArgs e) {
        window.SourceInitialized -= OnSourceInitialized;
        Apply(state.Snapshot());
    }

    private void OnSourceInitializedWithoutMemory(object? sender, EventArgs e) {
        window.SourceInitialized -= OnSourceInitializedWithoutMemory;
        PrepareCenterOnRestore();
    }

    // 視窗以最小化狀態第一次顯示且沒有可套用的記憶位置時，標記為第一次還原時置中。
    // App 以 Manual 宣告了明確的 Left 與 Top 時，尊重 App 的位置。
    private void PrepareCenterOnRestore() {
        if (window.WindowState != WindowState.Minimized) {
            return;
        }

        if (window.WindowStartupLocation == WindowStartupLocation.Manual
            && !double.IsNaN(window.Left)
            && !double.IsNaN(window.Top)
        ) {
            return;
        }

        isCenterPending = true;
    }

    private void Apply(WindowPlacementSettings settings) {
        try {
            nint handle = new WindowInteropHelper(window).Handle;
            if (handle == 0) {
                return;
            }

            bool canResize = window.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;
            (int Width, int Height)? fixedSize = null;
            if (!canResize) {
                // 固定大小的視窗必須沿用目前的尺寸；取不到時不套用，否則會以記憶的尺寸改變不可調整的視窗。
                if (!NativeMethods.GetWindowRect(handle, out NativeMethods.NativeRect current)) {
                    LogApplyFailed(null);
                    return;
                }

                fixedSize = (current.Right - current.Left, current.Bottom - current.Top);
            }

            PlacementDecision decision = WindowPlacementPolicy.Resolve(settings, monitorFromRect, fixedSize);
            if (decision.ApplyBounds && window.WindowState == WindowState.Minimized) {
                // 最小化的視窗無法設定一般狀態的外框，留到第一次還原時套用；期間視窗事件回報的是預設位置，不可覆蓋記憶值。
                deferredBounds = decision.Bounds;
                window.WindowStartupLocation = WindowStartupLocation.Manual;
            } else {
                // 先解除再套用，套用過程中引發的位置事件回報的就是套用後的實際外框。
                isRestorePending = false;
                if (decision.ApplyBounds) {
                    SetBounds(handle, decision.Bounds);
                } else {
                    // 記憶的位置無法套用而回到預設位置時，最小化啟動的視窗同樣在還原時置中。
                    PrepareCenterOnRestore();
                }
            }

            if (decision.Maximize && canResize) {
                if (window.WindowState == WindowState.Minimized) {
                    // 最小化啟動：第一次還原時才設為最大化。
                    state.SetPendingMaximize();
                } else {
                    window.WindowState = WindowState.Maximized;
                }
            }
        } catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception) {
            LogApplyFailed(exception);
        } finally {
            if (deferredBounds is null) {
                isRestorePending = false;
            }
        }
    }

    private void SetBounds(nint handle, PixelRect bounds) {
        // CenterScreen、CenterOwner 會覆蓋還原的位置。
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        if (!NativeMethods.SetWindowPos(
            handle,
            0,
            bounds.X,
            bounds.Y,
            bounds.Width,
            bounds.Height,
            NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate
        )) {
            LogApplyFailed(null);
        } else {
            LogApplied();
        }
    }

    // 最小化啟動時延後的外框，在視窗第一次回到一般狀態時套用。
    private void ApplyDeferredBounds() {
        if (deferredBounds is not { } bounds) {
            return;
        }

        nint handle = new WindowInteropHelper(window).Handle;
        if (handle == 0) {
            return;
        }

        deferredBounds = null;
        isRestorePending = false;
        try {
            SetBounds(handle, bounds);
        } catch (System.ComponentModel.Win32Exception exception) {
            LogApplyFailed(exception);
        }
    }

    // 最小化啟動且沒有可套用的記憶位置時，在視窗第一次回到一般狀態時，依視窗所在螢幕的工作區置中，不改變尺寸。
    private void ApplyDeferredCenter() {
        if (!isCenterPending) {
            return;
        }

        nint handle = new WindowInteropHelper(window).Handle;
        if (handle == 0 || NativeMethods.IsIconic(handle)) {
            return;
        }

        isCenterPending = false;
        if (!NativeMethods.GetWindowRect(handle, out NativeMethods.NativeRect rect)) {
            LogApplyFailed(null);
            return;
        }

        int width = rect.Right - rect.Left;
        int height = rect.Bottom - rect.Top;
        if (monitorFromRect(new PixelRect(rect.Left, rect.Top, width, height)) is not { } monitor) {
            return;
        }

        PixelRect workArea = monitor.WorkArea;
        int x = workArea.X + Math.Max(0, (workArea.Width - width) / 2);
        int y = workArea.Y + Math.Max(0, (workArea.Height - height) / 2);
        if (NativeMethods.SetWindowPos(
            handle,
            0,
            x,
            y,
            0,
            0,
            NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate
        )) {
            LogCentered();
        } else {
            LogApplyFailed(null);
        }
    }

    private void OnBoundsChanged(object? sender, EventArgs e) {
        UpdateNormalBounds();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) {
        UpdateNormalBounds();
    }

    private void OnStateChanged(object? sender, EventArgs e) {
        PlacementWindowState current = window.WindowState switch {
            WindowState.Maximized => PlacementWindowState.Maximized,
            WindowState.Minimized => PlacementWindowState.Minimized,
            _ => PlacementWindowState.Normal
        };

        if (current == PlacementWindowState.Normal) {
            ApplyDeferredBounds();
            ApplyDeferredCenter();
        }

        if (state.OnStateChanged(current)) {
            window.WindowState = WindowState.Maximized;
        }

        NotifyIfDirty();
    }

    private void OnClosed(object? sender, EventArgs e) {
        Dispose();
    }

    private void UpdateNormalBounds() {
        if (isDisposed || isRestorePending) {
            return;
        }

        nint handle = new WindowInteropHelper(window).Handle;
        if (handle == 0) {
            return;
        }

        // 以 HWND 的實際狀態把關，不以 WindowState 判定：最大化與最小化的轉換期間，位置事件可能在 WindowState 更新之前觸發，
        // 會把整個螢幕的外框或最小化的離螢幕座標記成一般外框。
        bool isNormal = !NativeMethods.IsZoomed(handle) && !NativeMethods.IsIconic(handle);
        if (!isNormal || !NativeMethods.GetWindowRect(handle, out NativeMethods.NativeRect rect)) {
            return;
        }

        int dpi = (int)Math.Round(VisualTreeHelper.GetDpi(window).PixelsPerInchX);
        state.OnNormalBounds(new PixelRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top), dpi, isNormal);
        NotifyIfDirty();
    }

    private void NotifyIfDirty() {
        if (!isDisposed && !persistence.IsSavingDisabled && state.IsDirty) {
            scheduler.NotifyChanged();
        }
    }

    // 計時器回呼在計時器執行緒；先切回 UI 執行緒再取快照，例外一律攔下，不使處理序終止。
    private void OnSaveDue() {
        try {
            window.Dispatcher.InvokeAsync(SaveAsync);
        } catch (Exception exception) {
            LogSaveFailed(exception);
        }
    }

    private async Task SaveAsync() {
        try {
            if (isDisposed || !state.IsDirty || persistence.IsSavingDisabled) {
                return;
            }

            WindowPlacementSettings snapshot = state.Snapshot();

            // 續行要回到 UI 執行緒才能更新追蹤狀態，不加 ConfigureAwait(false)。
            if (await persistence.SaveAsync(snapshot, CancellationToken.None)) {
                state.MarkSaved(snapshot);
            }
        } catch (Exception exception) {
            LogSaveFailed(exception);
        }
    }

    [LoggerMessage(EventId = 4872, Level = LogLevel.Debug, Message = "已套用記憶的視窗位置。")]
    private partial void LogApplied();

    [LoggerMessage(EventId = 4876, Level = LogLevel.Debug, Message = "沒有記憶的視窗位置，最小化啟動後第一次還原時已置中。")]
    private partial void LogCentered();

    [LoggerMessage(EventId = 4877, Level = LogLevel.Warning, Message = "視窗位置儲存失敗或逾時，已放棄。")]
    private partial void LogSaveFailed(Exception? exception);

    [LoggerMessage(EventId = 4875, Level = LogLevel.Warning, Message = "無法套用記憶的視窗位置，使用預設位置。")]
    private partial void LogApplyFailed(Exception? exception);
}
