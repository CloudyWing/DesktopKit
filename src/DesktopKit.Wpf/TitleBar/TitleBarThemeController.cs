using System.Windows;
using System.Windows.Interop;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 依設定的深淺色切換視窗標題列，使用 DWM 的深色標題列屬性。
/// </summary>
/// <remarks>
/// <see cref="Theme" /> 為 <see cref="TitleBarTheme.System" /> 時讀取 Windows 的應用程式模式並即時跟隨；
/// 與其他深淺色來源的連動由 App 接線，App 在深淺色改變時回到 UI 執行緒設定 <see cref="Theme" />。
/// 支援 Windows 10 組建 17763 以上，較舊的系統不會變更標題列。使用 <c>WindowChrome</c> 或自繪標題列的視窗不受影響。
/// 視窗控制代碼尚未建立時，等到視窗的 <c>SourceInitialized</c> 才套用。
/// 所有成員都必須在 UI 執行緒呼叫。
/// </remarks>
public sealed partial class TitleBarThemeController : IDisposable {
    private readonly Window window;
    private readonly ILogger<TitleBarThemeController> logger;
    private readonly TitleBarApplier applier;
    private readonly TitleBarThemeCore core;
    private readonly UserPreferenceChangedEventHandler preferenceChangedHandler;
    private bool isSubscribedToSystem;
    private bool isDisposed;
    private bool hasLoggedFailure;

    /// <summary>
    /// 初始化 <see cref="TitleBarThemeController" /> 類別的新執行個體，預設跟隨系統。
    /// </summary>
    /// <param name="window">要切換標題列的視窗。</param>
    /// <param name="logger">記錄器。</param>
    /// <exception cref="ArgumentNullException"><paramref name="window" /> 為 <see langword="null" />。</exception>
    public TitleBarThemeController(Window window, ILogger<TitleBarThemeController>? logger = null) {
        ArgumentNullException.ThrowIfNull(window);

        this.window = window;
        this.logger = logger ?? NullLogger<TitleBarThemeController>.Instance;
        applier = new TitleBarApplier(NativeMethods.SetWindowAttribute, Environment.OSVersion.Version.Build);
        core = new TitleBarThemeCore(() => SystemThemeReader.ReadIsDark(this.logger), TryApplyToWindow);
        preferenceChangedHandler = OnUserPreferenceChanged;

        window.Closed += OnWindowClosed;
        if (new WindowInteropHelper(window).Handle != 0) {
            core.OnHandleAvailable();
        } else {
            window.SourceInitialized += OnSourceInitialized;
        }

        UpdateSystemSubscription();
    }

    /// <summary>
    /// 取得或設定標題列的深淺色，預設為 <see cref="TitleBarTheme.System" />，設定時立即套用。必須在 UI 執行緒設定。
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">設定未定義的值。</exception>
    public TitleBarTheme Theme {
        get => core.Theme;
        set {
            core.SetTheme(value);
            UpdateSystemSubscription();
        }
    }

    /// <summary>
    /// 取得目前解析的結果是否為深色。作業系統不支援時仍反映解析結果，標題列不變。
    /// </summary>
    public bool IsDark => core.IsDark;

    /// <summary>
    /// 取消系統設定與視窗事件的訂閱，之後設定 <see cref="Theme" /> 不再套用。可重複呼叫。
    /// </summary>
    public void Dispose() {
        if (isDisposed) {
            return;
        }

        isDisposed = true;
        core.Dispose();
        window.Closed -= OnWindowClosed;
        window.SourceInitialized -= OnSourceInitialized;
        UpdateSystemSubscription();
    }

    private bool TryApplyToWindow(bool isDark) {
        nint handle = new WindowInteropHelper(window).Handle;
        bool isApplied = applier.TryApply(handle, isDark);
        if (isApplied) {
            LogApplied(isDark);
            return true;
        }

        // 同一個控制器只在第一次失敗時以 Information 記錄，之後降為 Debug，避免每次設定都重複。
        LogApplyFailed(hasLoggedFailure ? LogLevel.Debug : LogLevel.Information, isDark, applier.IsSupported);
        hasLoggedFailure = true;

        return false;
    }

    private void UpdateSystemSubscription() {
        bool shouldSubscribe = core.NeedsSystemSubscription;
        if (shouldSubscribe && !isSubscribedToSystem) {
            // 靜態事件，未取消會使視窗無法被回收，因此 Dispose 與視窗 Closed 都必須取消。
            SystemEvents.UserPreferenceChanged += preferenceChangedHandler;
            isSubscribedToSystem = true;
        } else if (!shouldSubscribe && isSubscribedToSystem) {
            SystemEvents.UserPreferenceChanged -= preferenceChangedHandler;
            isSubscribedToSystem = false;
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e) {
        window.SourceInitialized -= OnSourceInitialized;
        core.OnHandleAvailable();
    }

    private void OnWindowClosed(object? sender, EventArgs e) {
        Dispose();
    }

    // 事件在 SystemEvents 的執行緒觸發，回到 UI 執行緒再處理。
    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) {
        window.Dispatcher.BeginInvoke(() => core.OnSystemThemeChanged());
    }

    [LoggerMessage(EventId = 4701, Level = LogLevel.Debug, Message = "已套用標題列顏色，深色：{IsDark}。")]
    private partial void LogApplied(bool isDark);

    [LoggerMessage(EventId = 4702, Message = "無法套用標題列顏色，深色：{IsDark}，作業系統支援：{IsSupported}。")]
    private partial void LogApplyFailed(LogLevel level, bool isDark, bool isSupported);
}
