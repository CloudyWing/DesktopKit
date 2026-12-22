using System.Globalization;
using System.Windows;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// WPF Blazor Hybrid 桌面 App 的組裝入口：在 <see cref="Application" /> 的建構函式呼叫 <see cref="Attach" />，
/// 之後的啟動與關閉由入口依固定順序執行。
/// </summary>
/// <remarks>
/// 入口本身以單例實例註冊到服務容器，Razor 元件可以直接注入。
/// 服務容器由 Generic Host 建立，App 其餘服務以 <see cref="DesktopAppOptions.ConfigureHost" /> 註冊；
/// 未註冊 <see cref="IHostedService" /> 時，行為與一般服務容器相同。
/// 資料目錄的 App 名稱一律由 <see cref="DesktopAppOptions.StorageAppName" /> 決定，
/// 在 <see cref="DesktopAppOptions.ConfigureHost" /> 內再呼叫 <c>AddDesktopKitStorage</c> 不會改變它。
/// </remarks>
public sealed class DesktopApp {
    private const string ApplicationPropertyKey = "CloudyWing.DesktopKit.Hosting.DesktopApp";

    private readonly IDesktopAppRuntime runtime;
    private readonly DesktopAppStartupFlow startupFlow;
    private readonly DesktopAppShutdownFlow shutdownFlow;
    private TestSupportEnvironment? testSupport;
    private IReadOnlyList<string> arguments = [];

    internal DesktopApp(DesktopAppOptions options, IDesktopAppRuntime runtime) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(runtime);

        Options = options;
        this.runtime = runtime;

        // 啟用資訊只在第一次讀取時有效，建構時讀一次並快取。
        IsStartupTaskActivation = runtime.DetectStartupTaskActivation();
        shutdownFlow = new DesktopAppShutdownFlow(this, runtime);
        startupFlow = new DesktopAppStartupFlow(this, runtime, shutdownFlow.OnApplicationStopping);
    }

    /// <summary>
    /// 在 UI 執行緒、第一個啟用要求處理完成後觸發：第二個執行個體要求啟用時，事件在 UI 執行緒觸發。
    /// </summary>
    /// <remarks>
    /// 單一執行個體步驟停用或被取代時不會觸發。事件參數來自同一使用者的其他處理序，屬不受信任的輸入，使用前必須驗證。
    /// </remarks>
    public event EventHandler<ActivationRequestedEventArgs>? ActivationRequested;

    /// <summary>
    /// 取得 WPF 的 <see cref="System.Windows.Application" />。
    /// </summary>
    public Application Application => runtime.Application;

    /// <summary>
    /// 取得建立入口時使用的選項。
    /// </summary>
    public DesktopAppOptions Options { get; }

    /// <summary>
    /// 取得目前程序的套件身分；沒有套件身分時 <see cref="IPackageIdentity.HasIdentity" /> 為 <see langword="false" />。
    /// </summary>
    public IPackageIdentity PackageIdentity => runtime.PackageIdentity;

    /// <summary>
    /// 取得一個值，用以指出目前程序是否由 MSIX 的 StartupTask 開機啟動；非 MSIX 版恆為 <see langword="false" />。
    /// </summary>
    public bool IsStartupTaskActivation { get; }

    /// <summary>
    /// 取得命令列參數，不含入口保留給繪圖執行緒失效換手使用的參數；啟動之前為空集合。
    /// </summary>
    /// <remarks>
    /// 入口在啟動流程第一步剔除以 <c>--desktopkit-restart-after=</c> 與 <c>--desktopkit-restart-trigger=</c> 開頭的參數，
    /// 其餘參數原樣保留；單一執行個體轉送給主要執行個體的參數同樣不含這兩種參數。
    /// </remarks>
    public IReadOnlyList<string> Arguments {
        get => arguments;
        internal set => arguments = value;
    }

    /// <summary>
    /// 取得目前程序因繪圖執行緒失效而由前一個程序重新啟動的來源；不是由換手啟動時為 <see langword="null" />。
    /// </summary>
    /// <remarks>
    /// 啟動流程開始之前（<see cref="Attach(System.Windows.Application, DesktopAppOptions)" /> 當下）為 <see langword="null" />，
    /// 啟動流程第一步解析命令列之後才有值；需要在 <see cref="Attach(System.Windows.Application, DesktopAppOptions)" /> 當下判斷時，
    /// 改讀 <see cref="Environment.GetCommandLineArgs" />。是否提示使用者由 App 決定。
    /// </remarks>
    public RenderFailureTrigger? RenderFailureRestartTrigger { get; internal set; }

    /// <summary>
    /// 取得 Generic Host；建立之前為 <see langword="null" />。
    /// </summary>
    public IHost? Host { get; internal set; }

    /// <summary>
    /// 取得服務提供者，即 <see cref="Host" /> 的服務。
    /// </summary>
    /// <exception cref="InvalidOperationException">Generic Host 尚未建立。</exception>
    public IServiceProvider Services => Host?.Services
        ?? throw new InvalidOperationException("Generic Host 尚未建立。");

    /// <summary>
    /// 取得主視窗；建立之前為 <see langword="null" />。
    /// </summary>
    public Window? MainWindow { get; internal set; }

    /// <summary>
    /// 取得 BlazorWebView 宿主；建立之前為 <see langword="null" />。
    /// </summary>
    public BlazorWebViewHost? WebViewHost { get; internal set; }

    /// <summary>
    /// 取得系統匣圖示；停用或建立之前為 <see langword="null" />。
    /// </summary>
    public TrayIconService? Tray { get; internal set; }

    /// <summary>
    /// 取得關閉流程控制器；停用或建立之前為 <see langword="null" />。
    /// </summary>
    public WindowCloseController? CloseController { get; internal set; }

    /// <summary>
    /// 取得單一執行個體協調者；步驟停用、被取代或建立之前為 <see langword="null" />。
    /// </summary>
    public SingleInstanceCoordinator? SingleInstance { get; internal set; }

    /// <summary>
    /// 取得一個值，用以指出使用者資料目錄是否被 UI 測試支援的環境變數導向。
    /// </summary>
    public bool IsUserDataDirectoryRedirected => TestSupport.IsUserDataDirectoryRedirected;

    /// <summary>
    /// 取得一個值，用以指出啟動完成標記是否已啟用。
    /// </summary>
    public bool IsStartupMarkerEnabled => TestSupport.IsStartupMarkerEnabled;

    internal TestSupportEnvironment TestSupport {
        get => testSupport ??= TestSupportEnvironment.Read(Options.TestSupport, Environment.GetEnvironmentVariable);
        set => testSupport = value;
    }

    /// <summary>
    /// 在 <see cref="Application" /> 的建構函式建立入口，並執行 Velopack 步驟。
    /// </summary>
    /// <remarks>
    /// Velopack 必須在任何 UI 初始化之前執行，因此必須在 App 的建構函式呼叫。
    /// 其餘步驟在 <see cref="Application.Startup" /> 與 <see cref="Application.Exit" /> 事件執行。
    /// </remarks>
    /// <param name="application">App 的 <see cref="Application" />。</param>
    /// <param name="options">入口選項。</param>
    /// <returns>入口。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="application" /> 或 <paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="options" /> 的 <see cref="DesktopAppOptions.AppId" /> 為空白或含檔名不允許的字元，
    /// 單一執行個體步驟啟用且沒有設定 <c>Configure</c> 與 <c>Replacement</c> 時含英數字、點、連字號與底線以外的字元，
    /// <see cref="DesktopAppOptions.AppId" /> 與 <see cref="DesktopAppOptions.StorageAppName" /> 作為使用者資料目錄名稱不合法（含檔名不允許的字元、<c>.</c>、<c>..</c> 或以點與空白結尾），
    /// <see cref="VelopackStepOptions.StartupRegistrationValueName" /> 有值但為空白、含反斜線或控制字元，
    /// 或 <see cref="DesktopAppOptions.RootComponentType" /> 為 <see langword="null" /> 或未實作 <c>IComponent</c>。
    /// </exception>
    /// <exception cref="InvalidOperationException">同一個 <paramref name="application" /> 已經建立過入口。</exception>
    public static DesktopApp Attach(Application application, DesktopAppOptions options) {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        if (application.Properties.Contains(ApplicationPropertyKey)) {
            throw new InvalidOperationException("同一個 Application 只能建立一個 DesktopApp。");
        }

        // 先記下尚未套用任何設定的系統語言，之後才依保存值與選項決定要使用的語言。
        CultureInfo systemUICulture = CultureInfo.CurrentUICulture;
        WpfDesktopAppRuntime runtime = new(application);
        TestSupportEnvironment environment = TestSupportEnvironment.Read(options.TestSupport, Environment.GetEnvironmentVariable);

        // 此時服務容器尚未建立，先以暫存記錄器承接語言服務的記錄，BuildHost 之後補送到容器的記錄器。
        DeferredLogger<UICultureService> uiCultureLogger = new();
        UICultureService uiCultureService = ApplyUICulture(
            options,
            runtime.PackageIdentity,
            environment,
            systemUICulture,
            uiCultureLogger
        );

        DesktopApp app = new(options, runtime) {
            TestSupport = environment,
            UICultureService = uiCultureService,
            UICultureLogger = uiCultureLogger
        };
        application.Properties[ApplicationPropertyKey] = app;
        application.Startup += app.OnStartup;
        application.Exit += app.OnExit;
        app.startupFlow.RunConstruction();
        return app;
    }

    internal DesktopAppStartupFlow StartupFlow => startupFlow;

    internal DesktopAppShutdownFlow ShutdownFlow => shutdownFlow;

    internal UICultureService? UICultureService { get; set; }

    internal DeferredLogger<UICultureService>? UICultureLogger { get; set; }

    // 服務容器建立之前就會記錄（等待前一程序），BuildHost 之後補送到容器的記錄器。
    internal DeferredLogger<DesktopApp> RenderFailureLogger { get; } = new();

    // 單一執行個體協商早於服務容器建立，協商期間的記錄同樣在 BuildHost 之後補送。
    internal DeferredLogger<SingleInstanceCoordinator> SingleInstanceLogger { get; } = new();

    // Attach 當下的工作目錄，在工作目錄修正步驟之前取得；重啟新程序時沿用，使命令列中的相對路徑解析到相同位置。
    internal string InitialWorkingDirectory { get; } = Environment.CurrentDirectory;

    // 在建立任何 DesktopKit 選項與元件之前套用，使 DI 建立前的提示也採用指定語系。只設定 UI 語系，不動日期與數字格式。
    // 優先序為保存值、DesktopAppOptions.UICulture、系統語言；保存值為「跟隨系統」時使用系統語言，不使用 UICulture。
    // 沒有保存值也沒有選項時不改變任何語言。
    internal static UICultureService ApplyUICulture(
        DesktopAppOptions options,
        IPackageIdentity packageIdentity,
        TestSupportEnvironment environment,
        CultureInfo systemUICulture,
        ILogger<UICultureService>? logger = null
    ) {
        UserDataDirectoryOptions directoryOptions = new();
        DataDirectoryComposer.CreateConfigure(options, packageIdentity, environment)(directoryOptions);
        AtomicFileStore store = new(new UserDataDirectory(options.EffectiveStorageAppName, directoryOptions));

        // 選項指定的語言只在使用者從未選擇過時使用；使用者選擇跟隨系統後，使用 Windows 顯示語言。
        UICultureService service = new(store, systemUICulture, options.UICulture, logger);
        if (service.SelectedCulture is not null || options.UICulture is not null) {
            CultureInfo effective = service.EffectiveCulture;
            CultureInfo.CurrentUICulture = effective;
            CultureInfo.DefaultThreadCurrentUICulture = effective;
            DesktopKitLocalization.UICulture = effective;
        }

        return service;
    }

    internal void RaiseActivationRequested(ActivationRequestedEventArgs e) {
        ActivationRequested?.Invoke(this, e);
    }

    private async void OnStartup(object sender, StartupEventArgs e) {
        await startupFlow.RunStartupAsync(e.Args);
    }

    private void OnExit(object sender, ExitEventArgs e) {
        shutdownFlow.Run();
    }
}
