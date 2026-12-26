using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Velopack;
using DesktopThemeMode = CloudyWing.DesktopKit.MudBlazor.ThemeMode;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// <see cref="IDesktopAppRuntime" /> 的實際實作，以 Wpf、Velopack 與 Generic Host 的 API 執行各步驟。
/// </summary>
internal sealed partial class WpfDesktopAppRuntime : IDesktopAppRuntime {
    private readonly Application application;

    // 服務容器建立之前就交給啟動失敗守衛使用，BuildHost 之後把目標換成容器的記錄器，使守衛攔到的失敗與逾時能寫入記錄。
    private readonly ForwardingLogger logger = new();
    private IHost? host;
    private GlobalExceptionHandler? exceptionHandler;
    private IDisposable? exceptionHandlerResource;
    private IDisposable? placement;
    private TitleBarThemeController? titleBar;
    private ThemeService? themeService;
    private Action? themeChangedHandler;
    private SingleInstanceCoordinator? singleInstance;
    private IUpdateService? updateService;
    private DesktopApp? app;
    private UICultureThreadSync? cultureSync;
    private RenderFailureRecovery? renderFailureRecovery;
    private RenderFailureRecoveryOptions? renderFailureOptions;
    private UiThreadWatchdog? watchdog;
    private volatile MainWindowStateTracker? windowStateTracker;
    private volatile string startMinimizedArgument = new StartMinimizedOptions().Argument;

    internal WpfDesktopAppRuntime(Application application) {
        ArgumentNullException.ThrowIfNull(application);

        this.application = application;
    }

    public Application Application => application;

    public bool IsHostBuilt => host is not null;

    public IPackageIdentity PackageIdentity => WindowsPackageIdentity.Current;

    public bool DetectStartupTaskActivation() {
        if (!PackageIdentity.HasIdentity) {
            return false;
        }

        try {
            return global::Windows.ApplicationModel.AppInstance.GetActivatedEventArgs()?.Kind
                == global::Windows.ApplicationModel.Activation.ActivationKind.StartupTask;
        } catch (Exception exception) {
            // 此時服務容器尚未建立，沒有記錄器可用。
            System.Diagnostics.Trace.TraceWarning($"無法判定是否由 StartupTask 啟動：{exception.Message}");
            return false;
        }
    }

    public void RunVelopack(VelopackStepOptions options) {
        // 預設會在啟動時自動套用已下載的更新並重新啟動，與「使用者按下套用才套用」衝突，因此關閉。
        VelopackApp velopack = VelopackApp.Build().SetAutoApplyOnStartup(false);

        // 先於 Configure 註冊：解除安裝掛鉤以多播累加，DesktopKit 的掛鉤攔截全部例外，不受 App 之後掛的掛鉤影響。
        if (options.StartupRegistrationValueName is { } valueName) {
            velopack.OnBeforeUninstallFastCallback(VelopackUninstallHook.Create(valueName));
        }

        options.Configure?.Invoke(velopack);
        velopack.Run();
    }

    public bool EnsureWebView2Runtime(WebView2RuntimeOptions options) {
        return WebView2RuntimeGuard.EnsureAvailable(options);
    }

    public void ApplyWorkingDirectory(WorkingDirectoryOptions options) {
        WorkingDirectoryGuard.Apply(options);
    }

    public PreviousProcessWaitResult WaitForPreviousProcess(int processId, TimeSpan timeout) {
        return PreviousProcessWaiter.Wait(processId, timeout);
    }

    public void PrepareRenderFailureRecovery(DesktopApp app, RenderFailureRecoveryOptions options) {
        // 與 DesktopApp.ApplyUICulture 相同的資料目錄，使 UserDataDirectory 的導向、套件身分與 ConfigureDataDirectory 都生效。
        UserDataDirectoryOptions directoryOptions = new();
        DataDirectoryComposer.CreateConfigure(app.Options, PackageIdentity, app.TestSupport)(directoryOptions);
        AtomicFileStore store = new(new UserDataDirectory(app.Options.EffectiveStorageAppName, directoryOptions));

        renderFailureOptions = options;
        renderFailureRecovery = new RenderFailureRecovery(
            options,
            app.RenderFailureLogger,
            RenderFailureRestartArguments.PrependEntryAssemblyForDotnetHost(
                app.Arguments,
                Environment.ProcessPath,
                System.Reflection.Assembly.GetEntryAssembly()?.Location
            ),
            Environment.ProcessPath,
            Environment.ProcessId,
            app.InitialWorkingDirectory,
            new RenderFailureRestartHistory(store, app.RenderFailureLogger),
            () => GetShutdownState(app),
            () => windowStateTracker?.IsHiddenOrMinimized,
            () => startMinimizedArgument,
            () => DateTimeOffset.UtcNow,
            Thread.Sleep,
            RenderFailureRecovery.StartProcess,
            RenderFailureRecovery.TerminateCurrentProcess
        );
    }

    public void RequestRenderFailureRestart(RenderFailureTrigger trigger) {
        renderFailureRecovery?.RequestRestart(trigger);
    }

    public void StartRenderFailureMonitoring(DesktopApp app, string startMinimizedArgument) {
        RenderFailureRecovery? engine = renderFailureRecovery;
        RenderFailureRecoveryOptions? options = renderFailureOptions;
        if (engine is null || options is null) {
            return;
        }

        this.startMinimizedArgument = startMinimizedArgument;
        if (app.MainWindow is not null) {
            windowStateTracker = new MainWindowStateTracker(app.MainWindow);
        }

        watchdog = new UiThreadWatchdog(
            UiThreadWatchdog.CreateDispatcherProbe(application.Dispatcher),
            () => engine.RequestRestart(RenderFailureTrigger.Unresponsive),
            options.UnresponsiveTimeout,
            app.RenderFailureLogger
        );
        watchdog.Start();
    }

    public void StopRenderFailureMonitoring() {
        renderFailureRecovery?.Disarm();
        watchdog?.Dispose();
        watchdog = null;
        windowStateTracker?.Dispose();
        windowStateTracker = null;
    }

    public SingleInstanceNegotiation NegotiateSingleInstance(DesktopApp app, SingleInstanceOptions options) {
        singleInstance = SingleInstanceCoordinator.Create(options, app.SingleInstanceLogger);
        app.SingleInstance = singleInstance;
        return new SingleInstanceNegotiation(singleInstance.Outcome, singleInstance.TimedOutMessage);
    }

    public void ShowMessage(string message) {
        MessageBox.Show(message);
    }

    public void Shutdown(int exitCode) {
        application.Shutdown(exitCode);
    }

    public Task<bool> RunStartupGuardAsync(Func<CancellationToken, Task> startup, StartupGuardOptions options) {
        return StartupGuard.RunAsync(application, startup, options, logger);
    }

    public void BuildHost(DesktopApp app) {
        this.app = app;
        TestSupportEnvironment environment = app.TestSupport;
        host = DesktopAppHostFactory.Build(app, environment);
        app.Host = host;
        if (app.UICultureService is { } uiCultureService) {
            cultureSync = new UICultureThreadSync(uiCultureService, action => _ = application.Dispatcher.BeginInvoke(action));
        }

        ILoggerFactory? loggerFactory = host.Services.GetService<ILoggerFactory>();
        logger.Target = loggerFactory?.CreateLogger(typeof(DesktopApp).FullName!) ?? NullLogger.Instance;
        app.UICultureLogger?.Connect(loggerFactory?.CreateLogger<UICultureService>() ?? NullLogger<UICultureService>.Instance);
        app.RenderFailureLogger.Connect(loggerFactory?.CreateLogger<DesktopApp>() ?? NullLogger<DesktopApp>.Instance);
        app.SingleInstanceLogger.Connect(
            loggerFactory?.CreateLogger<SingleInstanceCoordinator>() ?? NullLogger<SingleInstanceCoordinator>.Instance
        );
        renderFailureRecovery?.SetBusyCoordinator(host.Services.GetService<IBusyCoordinator>());
        foreach (string variableName in environment.InvalidVariables) {
            LogInvalidTestSupportVariable(variableName);
        }
    }

    public void ObserveHostStopping(Action onStopping) {
        host!.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.Register(onStopping);
    }

    public IDisposable? AttachExceptionHandler(GlobalExceptionOptions options, DesktopApp app) {
        exceptionHandler = GlobalExceptionHandler.Attach(application, logger, options);
        exceptionHandlerResource = exceptionHandler;
        return exceptionHandler;
    }

    public void AdoptExceptionHandler(IDisposable? handler) {
        exceptionHandlerResource = handler;
    }

    public Task StartHostAsync(CancellationToken cancellationToken) {
        return host!.StartAsync(cancellationToken);
    }

    public void CreateMainWindow(DesktopApp app, bool attachHostToExceptionHandler) {
        MainWindowStepOptions options = app.Options.MainWindow;
        IServiceProvider services = app.Services;
        ILoggerFactory loggers = services.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance;

        Window window = options.Factory?.Invoke(app) ?? CreateDefaultWindow(app);
        app.MainWindow = window;
        Panel container = ResolveContainer(window);

        WebViewHostOptions webViewOptions = WebViewOptionsComposer.Compose(app, app.TestSupport);
        BlazorWebViewHost webViewHost = new(container, services, webViewOptions, loggers.CreateLogger<BlazorWebViewHost>());
        app.WebViewHost = webViewHost;
        webViewHost.Start();

        CreateTray(app, options, loggers);
        CreateCloseController(app, window, options, loggers);
        CreateTitleBar(window, options, services, loggers);

        application.MainWindow = window;
        if (attachHostToExceptionHandler) {
            exceptionHandler?.SetHost(webViewHost);
        }
    }

    public Task<IDisposable?> AttachWindowPlacementAsync(DesktopApp app, WindowPlacementOptions options, CancellationToken cancellationToken) {
        return AttachPlacementAsync(app, options, cancellationToken);
    }

    public void AdoptWindowPlacement(IDisposable? tracker) {
        placement = tracker;
    }

    public void PresentInitially(DesktopApp app, bool startMinimized) {
        StartMinimizedPresentOptions presentOptions = new() { Tray = app.Tray, Logger = logger };
        StartMinimized.Present(app.MainWindow!, startMinimized, presentOptions);
    }

    public void ShowWindow(DesktopApp app) {
        app.MainWindow!.Show();
    }

    public void SubscribeActivation(DesktopApp app, Action<ActivationRequestedEventArgs> handler) {
        // 事件在通知管道的背景執行緒觸發，只做轉送，切回 UI 執行緒再處理，避免阻塞第二個執行個體的等待。
        app.SingleInstance!.ActivationRequested += (_, e) => {
            _ = application.Dispatcher.BeginInvoke(new Action(() => handler(e)));
        };
    }

    public void RestoreWindow(DesktopApp app) {
        if (app.MainWindow is not null) {
            WindowActivation.Restore(app.MainWindow);
        }
    }

    public void WritePresentationSignal(DesktopApp app) {
        if (app.TestSupport.StartupMarkerPath is { } markerPath) {
            new PresentationSignalWriter(markerPath, logger).TryWrite(app.MainWindow);
        }
    }

    public void StartUpdateService() {
        // 解析服務會建立更新服務的執行個體，建構與啟動的失敗都不可中斷 App 啟動。
        try {
            host?.Services.GetService<IUpdateService>()?.Start();
        } catch (Exception exception) {
            LogUpdateServiceStartFailed(exception);
        }
    }

    public bool CaptureUpdateService() {
        updateService = host?.Services.GetService<IUpdateService>();
        return updateService is not null;
    }

    public void StopHost() {
        // 在執行緒集區執行並同步等待，避免擷取 UI 同步內容造成死結。
        cultureSync?.Dispose();
        IHost current = host!;
        Task.Run(() => current.StopAsync()).GetAwaiter().GetResult();
    }

    public void DisposeExceptionHandler() {
        exceptionHandlerResource?.Dispose();
    }

    public void ReleaseWindow() {
        Release(() => placement?.Dispose());
        Release(() => {
            if (themeService is not null && themeChangedHandler is not null) {
                themeService.Changed -= themeChangedHandler;
            }
        });
        Release(() => titleBar?.Dispose());
        Release(() => app?.CloseController?.Dispose());
        Release(() => app?.Tray?.Dispose());
        Release(() => app?.WebViewHost?.Dispose());
    }

    public void DisposeHost() {
        IHost current = host!;

        // 只實作 IAsyncDisposable 的服務在同步 Dispose 會擲例外，因此優先使用 DisposeAsync。
        if (current is IAsyncDisposable asyncDisposable) {
            Task.Run(async () => await asyncDisposable.DisposeAsync().ConfigureAwait(false)).GetAwaiter().GetResult();
            return;
        }

        current.Dispose();
    }

    public void DisposeSingleInstance() {
        singleInstance?.Dispose();
    }

    public void ApplyUpdateOnExit() {
        IUpdateService service = updateService!;

        // 必須是關閉流程的最後一步；在執行緒集區執行，方法內的 await 都不依賴 UI 執行緒，可同步等待。
        Task.Run(() => service.ApplyOnExitAsync()).GetAwaiter().GetResult();
    }

    public void RequestExit(DesktopApp app) {
        _ = application.Dispatcher.BeginInvoke(new Action(() => {
            if (app.CloseController is not null) {
                app.CloseController.RequestExit();
            } else {
                application.Shutdown();
            }
        }));
    }

    public void LogFailure(DesktopAppStep step, Exception exception) {
        LogStepFailed(step, exception);
    }

    // 各來源都可由任何執行緒讀取：Application.Exit 的關閉流程已開始時為 Exiting；使用者已要求結束或關閉流程進行中時為 ExitRequested。
    private RenderFailureShutdownState GetShutdownState(DesktopApp app) {
        DesktopAppShutdownFlow shutdown = app.ShutdownFlow;
        if (shutdown.IsExiting) {
            return RenderFailureShutdownState.Exiting;
        }

        if (shutdown.IsExitRequested || app.CloseController?.IsExitInProgress == true || windowStateTracker?.IsClosed == true) {
            return RenderFailureShutdownState.ExitRequested;
        }

        return RenderFailureShutdownState.None;
    }

    internal Window CreateDefaultWindow(DesktopApp app) {
        MainWindowStepOptions options = app.Options.MainWindow;
        Window window = new() {
            Title = options.Title ?? app.Options.EffectiveDisplayName,
            Width = options.Width,
            Height = options.Height,
            MinWidth = options.MinWidth,
            MinHeight = options.MinHeight,
            WindowStartupLocation = options.StartupLocation,
            Content = new Grid()
        };
        ApplyWindowIcon(window, options.IconUri);
        return window;
    }

    private void ApplyWindowIcon(Window window, Uri? iconUri) {
        if (iconUri is null) {
            return;
        }

        try {
            // OnLoad 讓讀取與解碼的失敗在這裡發生，不延後到視窗顯示時；
            // 直接指派解碼器的影格，WPF 才能從同一個解碼器挑選各種尺寸。
            window.Icon = BitmapFrame.Create(ResolveIconUri(iconUri), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        } catch (Exception exception) {
            LogWindowIconLoadFailed(exception);
        }
    }

    // 系統匣圖示接受相對的資源 URI；BitmapFrame 會把相對 URI 當成目前磁碟上的檔案路徑，因此先補上應用程式資源的基底。
    internal static Uri ResolveIconUri(Uri iconUri) {
        return iconUri.IsAbsoluteUri ? iconUri : new Uri(new Uri("pack://application:,,,/"), iconUri);
    }

    private static Panel ResolveContainer(Window window) {
        switch (window.Content) {
            case null:
                Grid grid = new();
                window.Content = grid;
                return grid;
            case Panel panel:
                return panel;
            default:
                throw new InvalidOperationException("主視窗的 Content 必須是 null 或 Panel，BlazorWebView 才能放入。");
        }
    }

    private async Task<IDisposable?> AttachPlacementAsync(DesktopApp app, WindowPlacementOptions options, CancellationToken cancellationToken) {
        IServiceProvider services = app.Services;
        return await WindowPlacementTracker.AttachAsync(
            app.MainWindow!,
            services.GetRequiredService<AtomicFileStore>(),
            options,
            services.GetService<ILogger<WindowPlacementTracker>>(),
            cancellationToken
        ).ConfigureAwait(false);
    }

    private void CreateTray(DesktopApp app, MainWindowStepOptions options, ILoggerFactory loggers) {
        if (!options.Tray.IsEnabled) {
            return;
        }

        TrayIconOptions trayOptions = new() { ToolTip = app.Options.EffectiveDisplayName };
        options.Tray.Configure?.Invoke(trayOptions, app);
        TrayIconService tray = new(trayOptions, loggers.CreateLogger<TrayIconService>());
        app.Tray = tray;
        tray.OpenRequested += (_, _) => RestoreWindow(app);
        tray.ExitRequested += (_, _) => RequestExitNow(app);
    }

    private void RequestExitNow(DesktopApp app) {
        if (app.CloseController is not null) {
            app.CloseController.RequestExit();
        } else {
            application.Shutdown();
        }
    }

    private static void CreateCloseController(DesktopApp app, Window window, MainWindowStepOptions options, ILoggerFactory loggers) {
        if (!options.CloseController.IsEnabled) {
            return;
        }

        WindowCloseOptions closeOptions = CreateCloseOptions(app, app.Services.GetService<IBusyCoordinator>());
        app.CloseController = new WindowCloseController(window, closeOptions, app.Tray, loggers.CreateLogger<WindowCloseController>());
    }

    internal static WindowCloseOptions CreateCloseOptions(DesktopApp app, IBusyCoordinator? busyCoordinator) {
        WindowCloseOptions closeOptions = new() {
            BusyCoordinator = busyCoordinator,
            NoticeTitle = app.Options.EffectiveDisplayName
        };
        app.Options.MainWindow.CloseController.Configure?.Invoke(closeOptions, app);
        return closeOptions;
    }

    private void CreateTitleBar(Window window, MainWindowStepOptions options, IServiceProvider services, ILoggerFactory loggers) {
        if (!options.TitleBarFollowsTheme) {
            return;
        }

        ThemeService? theme = services.GetService<ThemeService>();
        if (theme is null) {
            return;
        }

        TitleBarThemeController controller = new(window, loggers.CreateLogger<TitleBarThemeController>());
        titleBar = controller;
        themeService = theme;
        ApplyTitleBarTheme(controller, theme);

        // 主題服務的變更事件可能在任何執行緒觸發，標題列必須回到 UI 執行緒設定。
        themeChangedHandler = () => _ = window.Dispatcher.BeginInvoke(new Action(() => ApplyTitleBarTheme(controller, theme)));
        theme.Changed += themeChangedHandler;
    }

    private static void ApplyTitleBarTheme(TitleBarThemeController controller, ThemeService theme) {
        controller.Theme = theme.Mode switch {
            DesktopThemeMode.Light => TitleBarTheme.Light,
            DesktopThemeMode.Dark => TitleBarTheme.Dark,
            _ => TitleBarTheme.System
        };
    }

    private void Release(Action action) {
        try {
            action();
        } catch (Exception exception) {
            LogStepFailed(DesktopAppStep.ReleaseWindow, exception);
        }
    }

    [LoggerMessage(EventId = 4951, Level = LogLevel.Error, Message = "關閉流程的步驟 {Step} 失敗，已略過並繼續後續步驟。")]
    private partial void LogStepFailed(DesktopAppStep step, Exception exception);

    [LoggerMessage(EventId = 4952, Level = LogLevel.Warning, Message = "無法載入主視窗圖示，使用預設圖示並繼續啟動。")]
    private partial void LogWindowIconLoadFailed(Exception exception);

    [LoggerMessage(EventId = 4953, Level = LogLevel.Error, Message = "啟動更新服務失敗，已略過並繼續啟動。")]
    private partial void LogUpdateServiceStartFailed(Exception exception);

    [LoggerMessage(EventId = 4954, Level = LogLevel.Warning, Message = "環境變數 {VariableName} 的值不是完整路徑，已忽略。")]
    private partial void LogInvalidTestSupportVariable(string variableName);
}
