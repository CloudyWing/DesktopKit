using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using CloudyWing.DesktopKit.Core;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebView;
using Microsoft.AspNetCore.Components.WebView.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以程式碼建立並管理 <see cref="BlazorWebView" /> 的宿主，負責外部連結策略、WebView2 使用者資料夾，
/// 以及白屏、程序失敗與工作階段事件發生時的 WebView 重建與路由還原。
/// </summary>
/// <remarks>
/// 控制項以程式碼建立而不在 XAML 宣告，是因為重建時需要建立新的控制項。
/// 除 <see cref="RequestRebuild(string)" />、<see cref="RequestRebuild(string, bool)" />、<see cref="NavigateToAsync" /> 與
/// <see cref="TryHandleUnhandledException" /> 可由任何執行緒呼叫外，
/// 其餘成員都必須在 UI 執行緒呼叫。服務來源只需要 <see cref="IServiceProvider" />，
/// <c>ServiceCollection.BuildServiceProvider()</c> 與 Generic Host 的 <c>IHost.Services</c> 都適用。
/// 重建相關的時間設定在建構時讀取，之後修改 <see cref="WebViewHostOptions" /> 不會生效。
/// </remarks>
public sealed partial class BlazorWebViewHost : IDisposable {
    private readonly Panel container;
    private readonly IServiceProvider services;
    private readonly WebViewHostOptions options;
    private readonly ILogger<BlazorWebViewHost> logger;
    private readonly IPromptPresenterRegistry? promptRegistry;
    private readonly IFileDropRegistry? fileDropRegistry;
    private readonly WebViewFileDropReceiver? fileDropReceiver;
    private readonly WebViewGraphicsExceptionPolicy graphicsPolicy;
    private readonly WebViewRebuildScheduler scheduler;
    private readonly WebViewRouteRestorer routeRestorer;
    private readonly DisplayChangeEvaluator displayEvaluator;
    private readonly Dictionary<BlazorWebView, ViewHooks> hooks = [];
    private volatile BlazorWebView? view;
    private BlazorWebView? pendingView;
    private Window? ownerWindow;
    private WebViewRecoverySources? recoverySources;
    private WindowRestoreRebuildTrigger? restoreTrigger;
    private int started;
    private bool isWatchingFrameWindowEvents;
    private bool isFrameRecoveryUnsupportedLogged;
    private volatile bool disposed;
    private volatile bool ownerClosed;
    private volatile bool isAttachDeferred;

    /// <summary>
    /// 初始化 <see cref="BlazorWebViewHost" /> 類別的新執行個體。
    /// </summary>
    /// <param name="container">放置 BlazorWebView 的容器。</param>
    /// <param name="services">提供 Razor 元件注入服務的服務提供者。</param>
    /// <param name="options">宿主選項。</param>
    /// <param name="logger">記錄器。</param>
    /// <exception cref="ArgumentNullException"><paramref name="container" />、<paramref name="services" /> 或 <paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的字串或型別設定不合法。</exception>
    /// <exception cref="InvalidOperationException"><paramref name="options" /> 沒有設定 <see cref="WebViewHostOptions.RootComponentType" />。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options" /> 的重建時間設定不大於零，或超過約 49.7 天。</exception>
    public BlazorWebViewHost(
        Panel container,
        IServiceProvider services,
        WebViewHostOptions options,
        ILogger<BlazorWebViewHost>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        this.container = container;
        this.services = services;
        this.options = options;
        this.logger = logger ?? NullLogger<BlazorWebViewHost>.Instance;

        // 未使用確認對話框的 App 不會註冊，取得 null 時略過強制登出。此處屬應用程式組裝層，只在建構時解析一次。
        promptRegistry = services.GetService<IPromptPresenterRegistry>();

        // 沒有註冊拖放登錄服務的 App 不接收拖放，容器的屬性與事件維持原狀。
        fileDropRegistry = services.GetService<IFileDropRegistry>();
        if (fileDropRegistry is not null) {
            fileDropReceiver = new WebViewFileDropReceiver(container, () => view, fileDropRegistry, this.logger);
        }

        TimeProvider timeProvider = TimeProvider.System;
        graphicsPolicy = new WebViewGraphicsExceptionPolicy(timeProvider);
        routeRestorer = new WebViewRouteRestorer(timeProvider, this.logger);
        WebViewRebuilder<BlazorWebView> rebuilder = new(
            new Surface(this),
            new WebViewReleaser(options.Recovery.ReleaseTimeout, timeProvider, this.logger),
            routeRestorer,
            timeProvider,
            this.logger
        );
        RebuildBusyEvaluator busyEvaluator = new(
            [
                // 關閉流程進行中不重建，延後到流程結束；視窗真的關閉後由 Closed 事件停止排程。
                ("CloseState", () => CloseStateRegistry.IsCloseInProgress(ownerWindow)),
                // WebView2CompositionControl 在最小化的視窗中載入時無法建立 Direct3D 裝置，延後到視窗離開最小化再重建。
                ("Minimized", () => ownerWindow?.WindowState == WindowState.Minimized),
                ("BusyCoordinator", () => options.Recovery.BusyCoordinator?.IsBusy ?? false),
                ("IsBusy", () => options.Recovery.IsBusy?.Invoke() ?? false)
            ],
            this.logger
        );
        displayEvaluator = new DisplayChangeEvaluator(
            DisplayConfiguration.TryRead,
            () => FindCurrentCompositionControl() is { IsVisible: true },
            () => FindCurrentCompositionControl() is { } control
                ? CompositionFrameSource.ReadFrontBufferAvailable(control)
                : null
        );
        scheduler = new WebViewRebuildScheduler(
            timeProvider,
            options.Recovery.DebounceDelay,
            options.Recovery.BusyRecheckDelay,
            busyEvaluator.IsBusy,
            CanRebuild,
            rebuilder.RebuildAsync,
            action => container.Dispatcher.BeginInvoke(action),
            this.logger,
            displayEvaluator.Evaluate,
            RecheckFrames
        );
    }

    /// <summary>
    /// 建立第一個 <see cref="BlazorWebView" /> 並加入容器，同時開始訂閱重建的觸發來源。只能呼叫一次。
    /// </summary>
    /// <remarks>
    /// 視窗第一次顯示時若已是最小化，或呼叫時視窗已顯示且處於最小化，WebView 會延後到視窗第一次離開最小化才加入容器，延後期間 <see cref="RequestRebuild(string)" /> 的要求會被捨棄。
    /// </remarks>
    /// <exception cref="InvalidOperationException">已經呼叫過。</exception>
    /// <exception cref="ObjectDisposedException">已經釋放。</exception>
    public void Start() {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Interlocked.Exchange(ref started, 1) != 0) {
            throw new InvalidOperationException("BlazorWebViewHost 只能啟動一次。");
        }

        ownerWindow = Window.GetWindow(container);
        if (ownerWindow is not null) {
            ownerWindow.Closed += OnOwnerClosed;
        }

        recoverySources = new WebViewRecoverySources(
            options.Recovery.Triggers,
            (reason, isCheckRequired) => scheduler.Trigger(reason, false, isCheckRequired),
            logger
        );
        SubscribeWindowRestore();
        if (options.IsFrameRecoveryEnabled) {
            SubscribeFrameRecoveryWindowEvents();
        }

        if (ownerWindow is { IsVisible: true, WindowState: WindowState.Minimized }) {
            // 視窗已顯示且已最小化，沒有第一次顯示的事件可等；控制項在最小化狀態下 Loaded 會失敗，因此先不加入容器。
            view = CreateView();
            isAttachDeferred = true;
            ownerWindow.StateChanged += OnOwnerStateChangedWhileDeferred;
            LogAttachDeferred();
            return;
        }

        _ = CreateAndAttachNew();
        if (ownerWindow is { IsVisible: false }) {
            ownerWindow.IsVisibleChanged += OnOwnerFirstVisible;
        }
    }

    /// <summary>
    /// 手動或由 App 自訂的來源要求重建 WebView，不受 <see cref="WebViewRecoveryOptions.Triggers" /> 過濾，仍會經過防抖與忙碌延後。
    /// 可由任何執行緒呼叫。
    /// </summary>
    /// <remarks>
    /// 視窗第一次顯示即最小化，或呼叫 <see cref="Start" /> 時視窗已顯示且處於最小化，而 WebView 尚未加入容器時，到期的重建要求會被捨棄，WebView 於視窗第一次離開最小化時才加入。
    /// 視窗已載入 WebView 之後才最小化時，期間到期的重建視同忙碌，依 <see cref="WebViewRecoveryOptions.BusyRecheckDelay" /> 延後到視窗離開最小化才執行。
    /// </remarks>
    /// <param name="reason">觸發原因，用於記錄。</param>
    /// <exception cref="ArgumentException"><paramref name="reason" /> 為空白。</exception>
    public void RequestRebuild(string reason) {
        RequestRebuild(reason, false);
    }

    /// <summary>
    /// 手動或由 App 自訂的來源要求重建 WebView，可略過防抖時間。可由任何執行緒呼叫。
    /// </summary>
    /// <remarks>
    /// <paramref name="skipDelay" /> 為 <see langword="true" /> 時重建的到期時間為現在，仍受忙碌延後與關閉流程延後約束。
    /// 視窗第一次顯示即最小化，或呼叫 <see cref="Start" /> 時視窗已顯示且處於最小化，而 WebView 尚未加入容器時，到期的重建要求會被捨棄；視窗載入 WebView 之後才最小化時，重建延後到視窗離開最小化。
    /// 重建進行中收到的要求只合併原因，不會攜帶到重建之後，後續的重建仍以防抖排程。
    /// </remarks>
    /// <param name="reason">觸發原因，用於記錄。</param>
    /// <param name="skipDelay">若要略過防抖時間則為 <see langword="true" />；否則為 <see langword="false" />。</param>
    /// <exception cref="ArgumentException"><paramref name="reason" /> 為空白。</exception>
    public void RequestRebuild(string reason, bool skipDelay) {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (disposed) {
            return;
        }

        scheduler.Trigger(reason, skipDelay);
    }

    /// <summary>
    /// 導覽到指定的 base 相對路由，派送失敗時沿用路由還原的重試。可由任何執行緒呼叫，不顯示視窗。
    /// </summary>
    /// <remarks>
    /// 路由只允許 App 自身的相對路徑，外部網址由 <see cref="WebViewHostOptions.ExternalLinks" /> 管理。
    /// 視窗隱藏時，呼叫端先自行還原視窗。導覽與重建同時發生時，若重建已擷取過路由，導覽結果可能在重建後遺失，
    /// 回傳值仍為 <see langword="true" />。
    /// </remarks>
    /// <param name="route">base 相對路由，例如 <c>claude</c>、<c>/claude</c>、<c>claude?tab=1</c>。</param>
    /// <returns>已導覽時為 <see langword="true" />；期限用盡、派送失敗、宿主已釋放或視窗已關閉時為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentException"><paramref name="route" /> 為空白，或不是 App 自身的相對路徑。</exception>
    /// <exception cref="InvalidOperationException">尚未呼叫 <see cref="Start" />。</exception>
    public Task<bool> NavigateToAsync(string route) {
        // 參數與狀態檢查在同步部分擲出，不經由回傳的 Task。
        string normalized = WebViewRoute.NormalizeForNavigation(route);
        if (disposed) {
            return Task.FromResult(false);
        }

        if (Volatile.Read(ref started) == 0) {
            throw new InvalidOperationException("BlazorWebViewHost 尚未啟動。");
        }

        return NavigateCoreAsync(normalized);
    }

    /// <summary>
    /// 判斷未處理的例外是否為已知的 WebView2 圖形例外；是的話排程重建，呼叫端可以把例外標記為已處理。
    /// 可由任何執行緒呼叫。
    /// </summary>
    /// <remarks>
    /// <see cref="WebViewRecoveryOptions.Triggers" /> 未包含 <see cref="RecoveryTriggers.GraphicsException" /> 時一律回傳
    /// <see langword="false" />，也不會消耗吞下例外的次數。
    /// </remarks>
    /// <param name="exception">未處理的例外。</param>
    /// <returns>已吞下並排程重建時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="exception" /> 為 <see langword="null" />。</exception>
    public bool TryHandleUnhandledException(Exception exception) {
        ArgumentNullException.ThrowIfNull(exception);

        if (disposed || !RecoveryTriggerMap.IsEnabled(options.Recovery.Triggers, RecoveryTriggers.GraphicsException)) {
            return false;
        }

        GraphicsExceptionDecision decision = graphicsPolicy.Evaluate(exception);
        if (decision != GraphicsExceptionDecision.Swallow) {
            LogGraphicsExceptionNotSwallowed(decision.ToString());
            return false;
        }

        LogGraphicsExceptionSwallowed(exception);
        scheduler.Trigger(RecoveryTriggers.GraphicsException.ToString());
        return true;
    }

    /// <summary>
    /// 取得一個值，用以指出宿主目前是否在容器上接收檔案拖放。
    /// </summary>
    internal bool IsReceivingFileDrop => fileDropReceiver?.IsAttached ?? false;

    /// <summary>
    /// 為控制項建立畫面遺失的監看器。
    /// </summary>
    /// <param name="control">承載 WebView2 畫面的控制項。</param>
    /// <returns>
    /// 監看器；<see cref="WebViewHostOptions.IsFrameRecoveryEnabled" /> 為 <see langword="false" /> 或控制項不支援時為 <see langword="null" />。
    /// </returns>
    internal FrameLossMonitor? CreateFrameMonitor(FrameworkElement control) {
        if (!options.IsFrameRecoveryEnabled || ownerClosed) {
            return null;
        }

        CompositionFrameSource? source = CompositionFrameSource.TryCreate(
            control,
            () => ownerWindow?.WindowState != WindowState.Minimized
        );
        if (source is null) {
            // 每次重建都會再遇到同一個控制項版本，只記錄一次。
            if (!isFrameRecoveryUnsupportedLogged) {
                isFrameRecoveryUnsupportedLogged = true;
                LogFrameRecoveryUnsupported(control.GetType().Assembly.GetName().Version?.ToString() ?? "未知");
            }

            return null;
        }

        SubscribeFrameRecoveryWindowEvents();
        return new FrameLossMonitor(
            source,
            TimeProvider.System,
            action => container.Dispatcher.BeginInvoke(DispatcherPriority.Background, action),
            logger
        );
    }

    /// <inheritdoc />
    public void Dispose() {
        if (disposed) {
            return;
        }

        disposed = true;
        scheduler.Stop();
        fileDropReceiver?.Dispose();
        recoverySources?.Dispose();
        if (ownerWindow is not null) {
            ownerWindow.Closed -= OnOwnerClosed;
            ownerWindow.IsVisibleChanged -= OnOwnerFirstVisible;
            ownerWindow.StateChanged -= OnOwnerStateChangedWhileDeferred;
            if (restoreTrigger is not null) {
                ownerWindow.IsVisibleChanged -= OnOwnerVisibleChanged;
            }
        }

        StopFrameRecovery();

        foreach (BlazorWebView hooked in hooks.Keys.ToArray()) {
            Unhook(hooked);
        }

        if (view is not null) {
            Unsubscribe(view);
        }
    }

    private static void Unsubscribe(BlazorWebView target) {
        // 這些成員是委派型別的屬性而不是事件，無法以 -= 移除；改指定不引用宿主的空處理常式，使控制項不再持有宿主。
        target.UrlLoading = static (_, _) => { };
        target.BlazorWebViewInitializing = static (_, _) => { };
        target.BlazorWebViewInitialized = static (_, _) => { };
    }

    private static WebView2CompositionControl? FindCompositionControl(DependencyObject root) {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++) {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is WebView2CompositionControl control) {
                return control;
            }

            WebView2CompositionControl? nested = FindCompositionControl(child);
            if (nested is not null) {
                return nested;
            }
        }

        return null;
    }

    private WebView2CompositionControl? FindCurrentCompositionControl() {
        return view is { } current ? FindCompositionControl(current) : null;
    }

    private async Task<bool> NavigateCoreAsync(string route) {
        // 此方法的續行只記錄並回傳結果，不存取 WPF 物件；await 不加 ConfigureAwait(false)，使導覽完成後的續行與呼叫端的內容一致。
        bool navigated = await RunOnDispatcherAsync(container.Dispatcher, () => NavigateOnUiThreadAsync(route));

        string path = GetPathForLog(route);
        if (navigated) {
            LogNavigationCompleted(path);
        } else {
            LogNavigationNotCompleted(path);
        }

        return navigated;
    }

    /// <summary>
    /// 在 <paramref name="dispatcher" /> 的執行緒執行 <paramref name="work" />，目前已在該執行緒時直接執行。
    /// </summary>
    /// <remarks>
    /// <see cref="System.Windows.Threading.Dispatcher" /> 關閉時，排入的工作會被取消並擲出 <see cref="OperationCanceledException" />，
    /// 這代表視窗與宿主正在結束，視同導覽未完成而回傳 <see langword="false" />。導覽沒有呼叫端的取消權杖，因此沒有需要重新擲出的取消。
    /// </remarks>
    internal static async Task<bool> RunOnDispatcherAsync(System.Windows.Threading.Dispatcher dispatcher, Func<Task<bool>> work) {
        try {
            return dispatcher.CheckAccess()
                ? await work()
                : await await dispatcher.InvokeAsync(work);
        } catch (OperationCanceledException) {
            return false;
        }
    }

    private Task<bool> NavigateOnUiThreadAsync(string route) {
        // 每次嘗試都讀取目前使用中的控制項，重建期間控制項被取代時，後續嘗試改派到新控制項。
        return routeRestorer.RestoreAsync(
            route,
            work => view?.TryDispatchAsync(work) ?? Task.FromResult(false),
            () => !disposed && !ownerClosed && view is not null
        );
    }

    // 路由可能帶有查詢字串與片段，記錄只保留路徑部分。
    private static string GetPathForLog(string route) {
        int separator = route.AsSpan().IndexOfAny('?', '#');
        return separator < 0 ? route : route[..separator];
    }

    private bool CanRebuild() {
        return !disposed && !ownerClosed && !isAttachDeferred && view is not null;
    }

    private BlazorWebView CreateAndAttachNew() {
        BlazorWebView newView = CreateView();
        pendingView = newView;
        container.Children.Add(newView);
        view = newView;
        pendingView = null;
        displayEvaluator.CaptureBaseline();
        return newView;
    }

    private BlazorWebView CreateView() {
        Type rootComponentType = options.RootComponentType
            ?? throw new InvalidOperationException("必須設定 RootComponentType。");
        BlazorWebView newView = new() {
            HostPage = options.HostPage,
            Services = services
        };
        newView.RootComponents.Add(new RootComponent {
            Selector = options.RootSelector,
            ComponentType = rootComponentType
        });
        newView.UrlLoading = OnUrlLoading;
        newView.BlazorWebViewInitializing = OnWebViewInitializing;
        newView.BlazorWebViewInitialized = (_, e) => OnWebViewInitialized(newView, e);
        return newView;
    }

    private void SubscribeWindowRestore() {
        if (!RecoveryTriggerMap.IsEnabled(options.Recovery.Triggers, RecoveryTriggers.WindowRestoredFromHidden)) {
            return;
        }

        if (ownerWindow is null) {
            LogWindowRestoreWithoutOwner();
            return;
        }

        restoreTrigger = new WindowRestoreRebuildTrigger(ownerWindow.IsVisible);
        ownerWindow.IsVisibleChanged += OnOwnerVisibleChanged;
    }

    private void OnOwnerVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) {
        if (disposed || restoreTrigger is null || e.NewValue is not bool isVisible) {
            return;
        }

        restoreTrigger.OnVisibilityChanged(isVisible, (reason, skipDelay) => scheduler.Trigger(reason, skipDelay));
    }

    // WebView2CompositionControl 在視窗最小化的狀態下 Loaded 時無法建立 Direct3D 裝置而擲出例外。
    // 視窗第一次顯示時若已是最小化，先把控制項移出視覺樹，視窗第一次離開最小化時才加入。
    // 控制項的 Loaded 在視窗顯示之後才排入佇列，第一次顯示時移出可使它不會在最小化狀態下載入。
    private void OnOwnerFirstVisible(object sender, DependencyPropertyChangedEventArgs e) {
        if (e.NewValue is not true || ownerWindow is null) {
            return;
        }

        ownerWindow.IsVisibleChanged -= OnOwnerFirstVisible;
        if (disposed || ownerWindow.WindowState != WindowState.Minimized || view is not { IsLoaded: false } deferred) {
            return;
        }

        container.Children.Remove(deferred);
        isAttachDeferred = true;
        ownerWindow.StateChanged += OnOwnerStateChangedWhileDeferred;
        LogAttachDeferred();
    }

    private void OnOwnerStateChangedWhileDeferred(object? sender, EventArgs e) {
        if (ownerWindow is null || ownerWindow.WindowState == WindowState.Minimized) {
            return;
        }

        ownerWindow.StateChanged -= OnOwnerStateChangedWhileDeferred;
        isAttachDeferred = false;
        if (!disposed && !ownerClosed && view is { } deferred && !container.Children.Contains(deferred)) {
            container.Children.Add(deferred);
            displayEvaluator.CaptureBaseline();
        }
    }

    private void OnOwnerClosed(object? sender, EventArgs e) {
        ownerClosed = true;
        scheduler.Stop();
        StopFrameRecovery();
    }

    private void SubscribeFrameRecoveryWindowEvents() {
        if (isWatchingFrameWindowEvents || ownerWindow is null) {
            return;
        }

        isWatchingFrameWindowEvents = true;
        ownerWindow.StateChanged += OnOwnerStateChangedForFrames;
        ownerWindow.IsVisibleChanged += OnOwnerVisibleChangedForFrames;
        ownerWindow.Activated += OnOwnerActivatedForFrames;
    }

    private void StopFrameRecovery() {
        if (isWatchingFrameWindowEvents && ownerWindow is not null) {
            isWatchingFrameWindowEvents = false;
            ownerWindow.StateChanged -= OnOwnerStateChangedForFrames;
            ownerWindow.IsVisibleChanged -= OnOwnerVisibleChangedForFrames;
            ownerWindow.Activated -= OnOwnerActivatedForFrames;
        }

        foreach (ViewHooks viewHooks in hooks.Values) {
            viewHooks.FrameMonitor?.Dispose();
        }
    }

    private void OnOwnerStateChangedForFrames(object? sender, EventArgs e) {
        RecheckFrames();
    }

    private void OnOwnerVisibleChangedForFrames(object sender, DependencyPropertyChangedEventArgs e) {
        RecheckFrames();
    }

    private void OnOwnerActivatedForFrames(object? sender, EventArgs e) {
        RecheckFrames();
    }

    private void RecheckFrames() {
        foreach (ViewHooks viewHooks in hooks.Values) {
            viewHooks.FrameMonitor?.Recheck();
        }
    }

    private void OnUrlLoading(object? sender, UrlLoadingEventArgs e) {
        // 函式庫已把 App 自身網域的預設策略設為 OpenInWebView，以此判定是否為 App 內部導覽。
        bool isAppOrigin = e.UrlLoadingStrategy == UrlLoadingStrategy.OpenInWebView;
        LinkDecision decision = ExternalLinkPolicy.Decide(e.Url, isAppOrigin, options.ExternalLinks);
        e.UrlLoadingStrategy = decision switch {
            LinkDecision.OpenExternally => UrlLoadingStrategy.OpenExternally,
            LinkDecision.OpenInWebView => UrlLoadingStrategy.OpenInWebView,
            _ => UrlLoadingStrategy.CancelLoad
        };
    }

    private void OnWebViewInitializing(object? sender, BlazorWebViewInitializingEventArgs e) {
        string? userDataFolder = options.UserDataFolder;
        if (userDataFolder is null) {
            return;
        }

        string fullPath = Path.GetFullPath(userDataFolder);
        try {
            Directory.CreateDirectory(fullPath);
        } catch (Exception exception) {
            // 不降級為預設位置，例外原樣擲出，讓 App 知道設定的資料夾無法使用。
            LogUserDataFolderFailed(exception, fullPath);
            throw;
        }

        e.UserDataFolder = fullPath;
    }

    private void OnWebViewInitialized(BlazorWebView source, BlazorWebViewInitializedEventArgs e) {
        CoreWebView2? core = e.WebView.CoreWebView2;
        if (disposed || core is null) {
            return;
        }

        ViewHooks viewHooks = new(
            core,
            (_, args) => {
                if (args.IsSuccess) {
                    graphicsPolicy.MarkRendered();
                }
            },
            (_, args) => OnProcessFailed(source, args.ProcessFailedKind),
            OnPermissionRequested,
            CreateFrameMonitor(e.WebView)
        );
        hooks[source] = viewHooks;
        core.NavigationCompleted += viewHooks.NavigationCompleted;
        core.ProcessFailed += viewHooks.ProcessFailed;
        core.PermissionRequested += viewHooks.PermissionRequested;
    }

    private void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e) {
        WebViewPermissionRequestHandler.Apply(
            new CoreWebView2PermissionRequest(e),
            options.AllowedPermissions,
            LogPermissionSaveFailed,
            LogPermissionFailed,
            LogPermissionDecided
        );
    }

    private void OnProcessFailed(BlazorWebView source, CoreWebView2ProcessFailedKind kind) {
        // 已被取代的舊控制項的程序失敗不需要再重建。
        if (!ReferenceEquals(source, view)) {
            return;
        }

        recoverySources?.HandleProcessFailed(kind);
    }

    private void Unhook(BlazorWebView target) {
        if (!hooks.Remove(target, out ViewHooks? viewHooks)) {
            return;
        }

        viewHooks.FrameMonitor?.Dispose();
        try {
            viewHooks.Core.NavigationCompleted -= viewHooks.NavigationCompleted;
            viewHooks.Core.ProcessFailed -= viewHooks.ProcessFailed;
            viewHooks.Core.PermissionRequested -= viewHooks.PermissionRequested;
        } catch (Exception exception) {
            // 舊控制項的 WebView2 可能已經釋放，取消訂閱失敗只記錄。
            LogUnhookFailed(exception);
        }
    }

    [LoggerMessage(EventId = 4001, Level = LogLevel.Error, Message = "無法建立 WebView2 使用者資料夾：{Path}")]
    private partial void LogUserDataFolderFailed(Exception exception, string path);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Information, Message = "未處理的例外不是可吞下的 WebView2 圖形例外，判定結果：{Decision}")]
    private partial void LogGraphicsExceptionNotSwallowed(string decision);

    [LoggerMessage(EventId = 4003, Level = LogLevel.Warning, Message = "已吞下 WebView2 圖形例外並排程重建 WebView。")]
    private partial void LogGraphicsExceptionSwallowed(Exception exception);

    [LoggerMessage(EventId = 4004, Level = LogLevel.Debug, Message = "取消訂閱舊控制項的 WebView2 事件失敗。")]
    private partial void LogUnhookFailed(Exception exception);

    [LoggerMessage(EventId = 4005, Level = LogLevel.Information, Message = "權限請求 {Kind} 的決定：{State}。")]
    private partial void LogPermissionDecided(string kind, string state);

    [LoggerMessage(EventId = 4009, Level = LogLevel.Warning, Message = "處理權限請求時擲出例外，已維持拒絕。")]
    private partial void LogPermissionFailed(Exception exception);

    [LoggerMessage(EventId = 4010, Level = LogLevel.Warning, Message = "無法設定權限決定不寫入 WebView2 設定檔，改由處理常式決定本次結果。")]
    private partial void LogPermissionSaveFailed(Exception exception);

    [LoggerMessage(EventId = 4006, Level = LogLevel.Warning, Message = "已啟用還原時重建，但容器不在視窗內，不會訂閱視窗的可見性變更。")]
    private partial void LogWindowRestoreWithoutOwner();

    [LoggerMessage(EventId = 4011, Level = LogLevel.Information, Message = "視窗為最小化，WebView 延後到視窗第一次離開最小化才加入。")]
    private partial void LogAttachDeferred();

    [LoggerMessage(EventId = 4926, Level = LogLevel.Warning, Message = "目前的 WebView2 控制項（版本 {Version}）不支援自動補畫，畫面停在舊內容時不會自動恢復。")]
    private partial void LogFrameRecoveryUnsupported(string version);

    [LoggerMessage(EventId = 4007, Level = LogLevel.Information, Message = "已導覽到 {Path}。")]
    private partial void LogNavigationCompleted(string path);

    [LoggerMessage(EventId = 4008, Level = LogLevel.Warning, Message = "未能導覽到 {Path}，已超過期限、派送失敗或視窗已關閉。")]
    private partial void LogNavigationNotCompleted(string path);

    private sealed record ViewHooks(
        CoreWebView2 Core,
        EventHandler<CoreWebView2NavigationCompletedEventArgs> NavigationCompleted,
        EventHandler<CoreWebView2ProcessFailedEventArgs> ProcessFailed,
        EventHandler<CoreWebView2PermissionRequestedEventArgs> PermissionRequested,
        FrameLossMonitor? FrameMonitor
    );

    private sealed class Surface : IWebViewSurface<BlazorWebView> {
        private readonly BlazorWebViewHost host;

        internal Surface(BlazorWebViewHost host) {
            this.host = host;
        }

        public BlazorWebView Current
            => host.view ?? throw new InvalidOperationException("BlazorWebViewHost 尚未啟動。");

        public bool IsUiShutdownStarted => host.container.Dispatcher.HasShutdownStarted;

        public async Task<string?> CaptureRouteAsync(BlazorWebView target) {
            string? route = null;

            // 等待之後只取出字串結果，不碰 WPF 物件，因此不需要回到 UI 執行緒。
            bool dispatched = await target.TryDispatchAsync(provider => {
                NavigationManager navigation = provider.GetRequiredService<NavigationManager>();
                route = navigation.ToBaseRelativePath(navigation.Uri);
            }).ConfigureAwait(false);
            return dispatched ? route : null;
        }

        public BlazorWebView CreateAndAttachNew() {
            return host.CreateAndAttachNew();
        }

        public void RemoveHalfBuilt() {
            BlazorWebView? half = host.pendingView;
            host.pendingView = null;
            if (half is null) {
                return;
            }

            Unsubscribe(half);
            host.container.Children.Remove(half);
        }

        public void Collapse(BlazorWebView target) {
            target.Visibility = Visibility.Collapsed;
        }

        public void DetachPrompts() {
            host.promptRegistry?.DetachAll();
            host.fileDropRegistry?.DetachAll();
        }

        public ValueTask DisposeAsync(BlazorWebView target) {
            return target.DisposeAsync();
        }

        public bool ForceDispose(BlazorWebView target) {
            WebView2CompositionControl? control = FindCompositionControl(target);
            if (control is null) {
                return false;
            }

            control.Dispose();
            return true;
        }

        public void Remove(BlazorWebView target) {
            host.Unhook(target);
            Unsubscribe(target);
            host.container.Children.Remove(target);
        }

        public Task<bool> TryDispatchAsync(BlazorWebView target, Action<IServiceProvider> work) {
            return target.TryDispatchAsync(work);
        }

        public bool IsTargetValid(BlazorWebView target) {
            return !host.disposed && !host.ownerClosed && ReferenceEquals(target, host.view);
        }

        public WebViewRebuildEnvironment ReadEnvironment(BlazorWebView target) {
            WebView2CompositionControl? control = FindCompositionControl(target);
            return new WebViewRebuildEnvironment(
                DisplayConfiguration.TryRead()?.MonitorCount,
                control is null ? null : CompositionFrameSource.ReadFrontBufferAvailable(control)
            );
        }

        public bool TryPostProbe(Action callback) {
            if (host.container.Dispatcher.HasShutdownStarted) {
                return false;
            }

            _ = host.container.Dispatcher.BeginInvoke(DispatcherPriority.Send, callback);
            return true;
        }
    }
}
