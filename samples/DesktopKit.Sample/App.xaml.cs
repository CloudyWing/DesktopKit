using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Hosting;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Sample.Localization;
using CloudyWing.DesktopKit.Sample.Resources;
using CloudyWing.DesktopKit.Sample.Simulation;
using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using MudBlazor.Services;

namespace CloudyWing.DesktopKit.Sample;

/// <summary>
/// 示範以 <see cref="DesktopApp" /> 組裝啟動與關閉流程，App 只保留自己的服務註冊、命令列旗標與示範接線。
/// </summary>
public partial class App : Application {
    private const string RouteArgumentPrefix = "--route=";
    private const string UICultureArgumentPrefix = "--ui-culture=";
    private const string SimulateStartupFailureArgument = "--simulate-startup-failure";
    private const string SimulateStartupHangArgument = "--simulate-startup-hang";
    private const string FixWorkingDirectoryArgument = "--fix-working-directory";
    private const string WithoutTrayArgument = "--without-tray";
    private const string SimulateRenderFailureArgument = "--simulate-render-failure";

    private DesktopApp desktop = null!;
    private TrayUserNotificationService? notifications;
    private SleepPreventionGuard? sleepGuard;
    private DispatcherTimer? renderFailureTimer;
    private Action? unsubscribeCulture;

    /// <summary>
    /// 初始化 <see cref="App" /> 類別的新執行個體，並在任何 UI 初始化之前建立組裝入口（內含 Velopack 處理）。
    /// </summary>
    public App() {
        DesktopAppOptions options = new() {
            AppId = "DesktopKit.Sample",
            DisplayName = "DesktopKit Sample",
            RootComponentType = typeof(Components.Routes.App),
            UICulture = ReadUICultureArgument(),
            ConfigureHost = ConfigureServices,
            OnBeforeServices = SimulateStartupProblemAsync,
            OnMainWindowCreated = AttachSampleServices,
            OnStarted = StartSampleAsync,
            OnExiting = _ => ReleaseSampleServices(),
            // 隱藏到系統匣啟動時介面不繪製，由入口啟動更新服務才會自動檢查。
            StartUpdateServiceOnStartup = true
        };

        // 工作目錄修正預設關閉，帶參數才啟用以示範；入口在建立單一執行個體協調者之前執行。
        options.WorkingDirectory.Configure = (workingDirectory, app) => workingDirectory.IsEnabled = HasArgument(app, FixWorkingDirectoryArgument);

        // 只有模擬卡住的啟動才設定逾時，示範逾時後的訊息與結束碼。
        options.StartupGuard.Configure = (guard, app) => {
            if (HasArgument(app, SimulateStartupHangArgument)) {
                guard.Timeout = TimeSpan.FromSeconds(3);
            }
        };

        // MSIX 版的 StartupTask 不能帶命令列參數，開機啟動時是否最小化改由範例保存的偏好決定。
        options.InitialPresentation.Configure = (presentation, app) => presentation.StartMinimizedOnStartupTask
            = app.Services.GetRequiredService<SampleSystemServices>().StartMinimized;

        options.MainWindow.Factory = _ => new MainWindow();

        // 協調器有進行中的作業或關閉作業進行中時不重建；視窗由隱藏還原時也重建，避免隱藏期間已白屏。
        options.MainWindow.ConfigureWebView = (webView, _) => {
            webView.Recovery.Triggers |= RecoveryTriggers.WindowRestoredFromHidden;
            webView.Recovery.DebounceDelay = TimeSpan.FromSeconds(1);
        };

        options.MainWindow.CloseController.Configure = (close, app) => {
            SampleHostControl control = app.Services.GetRequiredService<SampleHostControl>();
            close.BehaviorProvider = () => control.CloseBehavior;
            close.ShutdownAsync = control.ShutdownAsync;
            close.ShutdownTimeout = TimeSpan.FromSeconds(3);
        };

        // 在「開啟」與「結束」之間加入自訂項目；設定在圖示建立之前完成，項目的文字與狀態在選單開啟前更新。
        options.MainWindow.Tray.Configure = ConfigureTrayMenu;

        // 取代 Show()：帶 --start-minimized 時隱藏到系統匣，--without-tray 時示範沒有系統匣的最小化。
        options.InitialPresentation.Replacement = (window, startMinimized, tray) => {
            ILogger logger = desktop.Services.GetRequiredService<ILoggerFactory>().CreateLogger<App>();
            StartMinimized.Present(
                window,
                startMinimized,
                new StartMinimizedPresentOptions { Tray = HasArgument(desktop, WithoutTrayArgument) ? null : tray, Logger = logger }
            );
        };

        // 與 StartupRegistrationOptions.ValueName 相同；Velopack 解除安裝前移除指向本程式的開機啟動值。
        options.Velopack.StartupRegistrationValueName = options.AppId;

        desktop = DesktopApp.Attach(this, options);

        // 事件在 UI 執行緒觸發；是否還原視窗由入口依啟動時最小化參數決定。
        desktop.ActivationRequested += (_, e) => _ = HandleActivationAsync(e);
    }

    // 示範系統匣選單的自訂項目：一般項目、勾選項目、分隔線與一層子選單。選單開啟前才以目前語言與狀態更新項目，
    // 所以執行中切換語言之後，下一次開啟的選單就是新語言。
    private static void ConfigureTrayMenu(TrayIconOptions tray, DesktopApp app) {
        IStringLocalizer<SampleTextResources> text = app.Services.GetRequiredService<IStringLocalizer<SampleTextResources>>();
        SampleHostControl control = app.Services.GetRequiredService<SampleHostControl>();
        IUICultureService cultureService = app.Services.GetRequiredService<IUICultureService>();

        TrayMenuItem showNotification = new(text["Tray.ShowNotification"]);
        showNotification.Click += (_, _) => control.ShowTrayBalloon?.Invoke();

        TrayMenuItem minimizeOnClose = new(text["Tray.MinimizeOnClose"]);
        minimizeOnClose.Click += (_, _) => control.CloseBehavior = control.CloseBehavior == CloseBehavior.MinimizeToTray
            ? CloseBehavior.Exit
            : CloseBehavior.MinimizeToTray;

        // 「繁體中文」「English」是各語言的自稱，不隨介面語言翻譯。
        TrayMenuItem followSystem = new(text["Settings.Language.System"]);
        TrayMenuItem traditionalChinese = new("繁體中文");
        TrayMenuItem english = new("English");
        (SampleLanguage Language, TrayMenuItem Item)[] languages = [
            (SampleLanguage.System, followSystem),
            (SampleLanguage.TraditionalChinese, traditionalChinese),
            (SampleLanguage.English, english)
        ];
        foreach ((SampleLanguage language, TrayMenuItem item) in languages) {
            // 儲存失敗的提示由設定頁負責，這裡不處理結果；失敗時語言維持原狀，下一次開啟選單依實際語言勾選。
            item.Click += (_, _) => _ = cultureService.SetCultureAsync(language.ToCulture());
        }

        TrayMenuItem languageMenu = new(text["Tray.Language"], [followSystem, traditionalChinese, english]);

        tray.ToolTip = text["Tray.ToolTip"];
        tray.MenuItems.Add(showNotification);
        tray.MenuItems.Add(minimizeOnClose);
        tray.MenuItems.Add(new TrayMenuSeparator());
        tray.MenuItems.Add(languageMenu);
        tray.MenuItems.Add(new TrayMenuSeparator());

        tray.MenuOpening = () => {
            showNotification.Text = text["Tray.ShowNotification"];
            minimizeOnClose.Text = text["Tray.MinimizeOnClose"];
            minimizeOnClose.IsChecked = control.CloseBehavior == CloseBehavior.MinimizeToTray;
            languageMenu.Text = text["Tray.Language"];
            followSystem.Text = text["Settings.Language.System"];

            SampleLanguage displayed = cultureService.GetDisplayedLanguage();
            foreach ((SampleLanguage language, TrayMenuItem item) in languages) {
                item.IsChecked = language == displayed;
            }
        };
    }

    private static bool HasArgument(DesktopApp app, string argument) {
        return app.Arguments.Contains(argument, StringComparer.Ordinal);
    }

    // DesktopApp 建立時就要決定語言，此時 DesktopApp.Arguments 仍是空集合，所以直接讀取程序的命令列。
    // 帶 --ui-culture=en-US 這類參數可示範 App 指定預設語言：使用者從未選擇語言時，設定頁顯示的是這個語言而非「跟隨系統」。
    private static CultureInfo? ReadUICultureArgument() {
        string? name = Environment.GetCommandLineArgs()
            .Skip(1)
            .FirstOrDefault(argument => argument.StartsWith(UICultureArgumentPrefix, StringComparison.Ordinal))
            ?[UICultureArgumentPrefix.Length..];
        if (string.IsNullOrWhiteSpace(name)) {
            return null;
        }

        try {
            return CultureInfo.GetCultureInfo(name, predefinedOnly: true);
        } catch (CultureNotFoundException) {
            // 名稱無效時視同未指定。
            return null;
        }
    }

    // 順序不變，App 先註冊的注入點優先於套件的預設實作。
    private static void ConfigureServices(HostApplicationBuilder builder, DesktopApp app) {
        IServiceCollection services = builder.Services;
        services.AddLogging();
        services.AddDesktopKitBusyCoordinator();
        services.AddSingleton(new ExternalLauncherOptions { AllowedFileExtensions = [".txt", ".xlsx"] });
        services.AddDesktopKitWpfSystemServices();
        services.AddDesktopKitFileOperations();
        services.AddSingleton<SampleSystemServices>();
        services.AddSingleton<SampleOperationRunner>();
        services.AddMudServices();
        services.AddSingleton<SampleHostControl>();
        services.AddSingleton<SampleDistributionSimulation>();
        services.AddSingleton<IPackageIdentity, SamplePackageIdentity>();

        services.AddSingleton<IThemePreferenceStore, FileThemePreferenceStore>();
        services.AddSingleton<IStringLocalizer<SampleTextResources>, DesktopKitStringLocalizer<SampleTextResources>>();
        services.AddSingleton<FakeUpdateEngine>();
        services.AddSingleton<IUpdateEngine>(provider => provider.GetRequiredService<FakeUpdateEngine>());
        services.AddSingleton<SampleApplyGate>();
        services.AddSingleton<IUpdateApplyGate>(provider => provider.GetRequiredService<SampleApplyGate>());
        services.AddSingleton<SampleApplyHook>();
        services.AddSingleton<IUpdateApplyHook>(provider => provider.GetRequiredService<SampleApplyHook>());

        services.AddDesktopKitMudBlazor();
        services.AddDesktopKitUpdates("https://github.com/CloudyWing/DesktopKit", options => {
            options.IsPeriodicCheckEnabled = true;
        });
    }

    private static async Task SimulateStartupProblemAsync(DesktopApp app, CancellationToken cancellationToken) {
        if (HasArgument(app, SimulateStartupFailureArgument)) {
            throw new InvalidOperationException("示範用的啟動失敗。");
        }

        if (HasArgument(app, SimulateStartupHangArgument)) {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
    }

    // 主視窗、系統匣與宿主建立之後，接上示範用的通知、防睡眠與示範頁的控制點。
    private Task AttachSampleServices(DesktopApp app, CancellationToken cancellationToken) {
        IServiceProvider services = app.Services;
        ILoggerFactory loggers = services.GetRequiredService<ILoggerFactory>();
        SampleHostControl control = services.GetRequiredService<SampleHostControl>();
        BlazorWebViewHost webViewHost = app.WebViewHost!;
        TrayIconService tray = app.Tray!;

        // 通知在圖示隱藏時先顯示圖示；作業期間不睡眠依忙碌協調器的作業鍵，沒有鍵的作業無法指定。
        notifications = new TrayUserNotificationService(
            tray,
            new TrayNotificationOptions { ShowTrayIconIfHidden = true },
            loggers.CreateLogger<TrayUserNotificationService>()
        );
        // 通知服務只交還資料，點擊通知時由 App 自己還原主視窗。Clicked 在 UI 執行緒觸發。
        Window mainWindow = app.MainWindow!;
        notifications.Clicked += (_, _) => WindowActivation.Restore(mainWindow);
        sleepGuard = new SleepPreventionGuard(
            services.GetRequiredService<IOperationKeyMonitor>(),
            new SleepPreventionOptions { Keys = [SampleSystemServices.SleepKey] },
            loggers.CreateLogger<SleepPreventionGuard>()
        );
        SleepPreventionGuard guard = sleepGuard;
        services.GetRequiredService<SampleSystemServices>().Attach(notifications, () => guard.IsPreventingSleep);

        // 系統匣的提示文字不隨語言切換自動更新。CultureChanged 可能在非 UI 執行緒觸發，SetToolTip 可直接呼叫。
        IStringLocalizer<SampleTextResources> text = services.GetRequiredService<IStringLocalizer<SampleTextResources>>();
        IUICultureService cultureService = services.GetRequiredService<IUICultureService>();
        void UpdateToolTip(object? sender, EventArgs e) => tray.SetToolTip(text["Tray.ToolTip"]);
        cultureService.CultureChanged += UpdateToolTip;
        unsubscribeCulture = () => cultureService.CultureChanged -= UpdateToolTip;
        UpdateToolTip(cultureService, EventArgs.Empty);

        control.ThrowUnhandled = () => _ = Dispatcher.BeginInvoke(
            new Action(() => throw new InvalidOperationException("示範用的未處理例外。"))
        );
        control.RebuildWebView = () => webViewHost.RequestRebuild("sample");
        control.RebuildWebViewNow = () => webViewHost.RequestRebuild("sample", skipDelay: true);
        control.NavigateTo = webViewHost.NavigateToAsync;
        control.ShowTrayBalloon = () => {
            // 氣泡需要圖示已顯示，示範時先顯示圖示。
            if (tray.TryShow()) {
                tray.TryShowBalloon("DesktopKit Sample", "這是一則系統匣通知。", StatusKind.Info);
            }
        };

        return Task.CompletedTask;
    }

    private Task StartSampleAsync(DesktopApp app) {
        ScheduleRenderFailureSimulation(app);
        return NavigateFromArgumentsAsync(app.Arguments);
    }

    // 示範繪圖執行緒失效的偵測與換手：帶 --simulate-render-failure 啟動時，20 秒後在 UI 執行緒擲出與 WPF 繪圖失效相同的例外，
    // 套件以新程序重新啟動範例。RenderFailureRestartTrigger 有值表示這個程序是換手產生的，此時不再擲出，避免無限換手；
    // 這同時示範 App 如何從 DesktopApp 讀取重啟來源。
    private void ScheduleRenderFailureSimulation(DesktopApp app) {
        if (app.RenderFailureRestartTrigger is not null || !HasArgument(app, SimulateRenderFailureArgument)) {
            return;
        }

        renderFailureTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        renderFailureTimer.Tick += (_, _) => {
            renderFailureTimer.Stop();
            throw new COMException("simulated render thread failure", unchecked((int)0x88980406));
        };
        renderFailureTimer.Start();
    }

    private void ReleaseSampleServices() {
        renderFailureTimer?.Stop();
        unsubscribeCulture?.Invoke();
        sleepGuard?.Dispose();
        notifications?.Dispose();
    }

    private async Task HandleActivationAsync(ActivationRequestedEventArgs e) {
        desktop.Services.GetRequiredService<SampleHostControl>().SetLastActivation(e.Arguments, e.IsTruncated);
        await NavigateFromArgumentsAsync(e.Arguments);
    }

    private async Task NavigateFromArgumentsAsync(IReadOnlyList<string> arguments) {
        string? route = arguments
            .FirstOrDefault(argument => argument.StartsWith(RouteArgumentPrefix, StringComparison.Ordinal))
            ?[RouteArgumentPrefix.Length..];
        if (route is null || desktop.WebViewHost is null) {
            return;
        }

        try {
            await desktop.WebViewHost.NavigateToAsync(route);
        } catch (ArgumentException) {
            // 參數是不受信任的輸入，不是 App 自身的相對路由時直接忽略。
        }
    }
}
