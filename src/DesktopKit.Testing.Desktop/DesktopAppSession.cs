using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text.Json;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Conditions;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace CloudyWing.DesktopKit.Testing.Desktop;

/// <summary>
/// 桌面 App 的 UI 測試工作階段：以獨立的暫存資料目錄啟動受測 App，等待啟動完成，
/// 提供元素等待、對話框文字讀取、截圖與關閉，並在釋放時清理處理序與暫存目錄。
/// </summary>
/// <remarks>
/// <para>
/// 受測 App 必須讀取 <see cref="DesktopAppLaunchOptions.UserDataDirectoryVariable" /> 與
/// <see cref="DesktopAppLaunchOptions.StartupMarkerVariable" />（使用 <c>DesktopKit.Hosting</c> 的入口時已內建），
/// 否則會使用真實的使用者資料目錄，且等不到啟動完成標記。
/// 同一個 App 已在執行時，新的處理序會依該 App 的單一執行個體行為結束，<see cref="Launch" /> 以「標記出現前結束」回報。
/// </para>
/// <para>
/// 以最小化啟動的 App 在視窗還原之前不繪製介面，也不寫入啟動完成標記，改用 <see cref="LaunchMinimized" />。
/// </para>
/// </remarks>
public sealed class DesktopAppSession : IDisposable {
    private const int ProcessExitWaitMilliseconds = 5000;

    private static readonly TimeSpan DefaultElementTimeout = TimeSpan.FromSeconds(20);

    private readonly DesktopAppLaunchOptions options;
    private readonly Process process;
    private readonly bool isMinimizedLaunch;
    private readonly ProcessStartInfo activationStartInfo;
    private Window? mainWindow;
    private nint mainWindowHandle;
    private volatile bool hasBeenShown;
    private int isDisposed;

    private DesktopAppSession(
        DesktopAppLaunchOptions options,
        string workingRoot,
        string dataDirectory,
        string markerPath,
        Process process,
        FlaUI.Core.Application application,
        UIA3Automation automation,
        ProcessStartInfo activationStartInfo,
        Window? mainWindow,
        nint mainWindowHandle,
        bool isMinimizedLaunch
    ) {
        this.options = options;
        WorkingRoot = workingRoot;
        DataDirectory = dataDirectory;
        MarkerPath = markerPath;
        this.process = process;
        Application = application;
        Automation = automation;
        this.activationStartInfo = activationStartInfo;
        this.mainWindow = mainWindow;
        this.mainWindowHandle = mainWindowHandle;
        this.isMinimizedLaunch = isMinimizedLaunch;
    }

    /// <summary>
    /// 取得工作階段的暫存根目錄，位於 <c>%TEMP%\&lt;TemporaryRootName&gt;\&lt;Guid&gt;</c>。
    /// </summary>
    public string WorkingRoot { get; }

    /// <summary>
    /// 取得導向給受測 App 的使用者資料目錄，位於 <see cref="WorkingRoot" /> 之下，啟動前已建立。
    /// </summary>
    public string DataDirectory { get; }

    /// <summary>
    /// 取得啟動完成標記檔的路徑。
    /// </summary>
    public string MarkerPath { get; }

    /// <summary>
    /// 取得受測處理序的識別碼。
    /// </summary>
    public int ProcessId => Application.ProcessId;

    /// <summary>
    /// 取得 FlaUI 的 <see cref="FlaUI.Core.Application" />。
    /// </summary>
    public FlaUI.Core.Application Application { get; }

    /// <summary>
    /// 取得 UIA3 自動化物件。
    /// </summary>
    public UIA3Automation Automation { get; }

    /// <summary>
    /// 取得受測 App 的主視窗。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 以 <see cref="Launch" /> 啟動時，回傳啟動時取得的主視窗；工作階段釋放或處理序結束之後仍回傳同一個物件。
    /// </para>
    /// <para>
    /// 以 <see cref="LaunchMinimized" /> 啟動時，主視窗從未顯示之前無法取得。由 <see cref="RestoreMainWindow" />
    /// 或其他途徑（例如點擊系統匣圖示）顯示之後即可取得。工作階段釋放或處理序結束之後無法取得。
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// 以 <see cref="LaunchMinimized" /> 啟動，且主視窗從未顯示，或受測處理序已結束、工作階段已釋放。
    /// </exception>
    public Window MainWindow {
        get {
            if (!isMinimizedLaunch) {
                return mainWindow!;
            }

            ThrowIfProcessGone();
            return Volatile.Read(ref mainWindow) ?? AcquireMainWindow();
        }
    }

    /// <summary>
    /// 取得主視窗目前的顯示狀態，每次讀取都重新查詢。
    /// </summary>
    /// <remarks>
    /// 不經 UIA 查詢，受測 App 的 UI 執行緒停住時仍會返回。
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// 受測處理序已結束或工作階段已釋放，主視窗已關閉，或啟動時沒有取得主視窗的控制代碼。
    /// </exception>
    public DesktopWindowState MainWindowState {
        get {
            ThrowIfProcessGone();
            nint handle = ResolveMainWindowHandle();
            if (handle == 0) {
                return isMinimizedLaunch
                    ? DesktopWindowState.Hidden
                    : throw new InvalidOperationException("啟動時沒有取得主視窗的控制代碼，無法查詢狀態。");
            }

            DesktopWindowState state = NativeWindows.GetState(handle, process.Id)
                ?? throw new InvalidOperationException("主視窗已關閉。");
            if (state != DesktopWindowState.Hidden) {
                hasBeenShown = true;
            }

            return state;
        }
    }

    /// <summary>
    /// 取得一個值，用以指出受測處理序是否已結束。
    /// </summary>
    public bool HasExited => Application.HasExited;

    /// <summary>
    /// 取得受測處理序的結束碼；尚未結束時，或工作階段已釋放而無法取得時為 <see langword="null" />。
    /// </summary>
    public int? ExitCode => TryGetExitCode(process);

    /// <summary>
    /// 啟動受測 App 並等待啟動完成。
    /// </summary>
    /// <param name="options">啟動選項。</param>
    /// <returns>工作階段。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的值不合法。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options" /> 的時間設定不大於零，或超過上限；逾時上限約 49.7 天，輪詢間隔上限約 24.8 天。</exception>
    /// <exception cref="FileNotFoundException">執行檔不存在。</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">執行檔不是有效的 Windows 程式，或沒有執行權限而無法啟動處理序。</exception>
    /// <exception cref="InvalidOperationException">受測處理序在啟動完成標記出現之前或剛出現之後就結束，訊息含結束碼。</exception>
    /// <exception cref="TimeoutException">
    /// 在 <see cref="DesktopAppLaunchOptions.StartupTimeout" /> 內沒有出現啟動完成標記，或標記出現之後在剩餘的時間內找不到主視窗，
    /// 兩段等待合計不超過 <see cref="DesktopAppLaunchOptions.StartupTimeout" />。
    /// </exception>
    public static DesktopAppSession Launch(DesktopAppLaunchOptions options) {
        (string workingRoot, string dataDirectory, string markerPath) = PrepareDirectories(options);

        Process? process = null;
        FlaUI.Core.Application? application = null;
        UIA3Automation? automation = null;
        try {
            ProcessStartInfo startInfo = DesktopAppStartInfoFactory.Create(options, dataDirectory, markerPath);
            // 在啟動當下建立，之後呼叫端修改選項不影響第二個執行個體。
            ProcessStartInfo activationStartInfo = DesktopAppStartInfoFactory.CreateForActivation(startInfo);

            process = StartProcess(startInfo);
            Process started = process;

            // 標記與主視窗共用同一個啟動時限，不各自再取得完整的 StartupTimeout。
            long startTimestamp = TimeProvider.System.GetTimestamp();
            StartupMarkerWaitResult result = StartupMarkerWaiter.Wait(
                markerPath,
                () => started.HasExited,
                options.StartupTimeout,
                options.PollInterval,
                TimeProvider.System
            );

            switch (result) {
                case StartupMarkerWaitResult.Exited:
                    throw new InvalidOperationException(
                        $"受測 App 在啟動完成標記出現之前就結束了，結束碼 {TryGetExitCode(started)}。可能已有同一個 App 的執行個體在執行。"
                    );
                case StartupMarkerWaitResult.TimedOut:
                    throw new TimeoutException($"受測 App 在 {options.StartupTimeout} 內沒有寫入啟動完成標記。");
            }

            TimeSpan remaining = GetRemainingTimeout(options.StartupTimeout, TimeProvider.System.GetElapsedTime(startTimestamp));
            if (remaining <= TimeSpan.Zero) {
                throw new TimeoutException($"受測 App 在 {options.StartupTimeout} 內沒有出現主視窗。");
            }

            application = Attach(started, "啟動完成標記");
            automation = new UIA3Automation();
            Window mainWindow = application.GetMainWindow(automation, remaining)
                ?? throw new TimeoutException($"受測 App 在 {options.StartupTimeout} 內沒有出現主視窗。");
            // 透過 UIA 讀取控制代碼需要視窗回應，UI 執行緒停住時會一直等待，因此在啟動完成時先取得。
            nint handle = mainWindow.Properties.NativeWindowHandle.ValueOrDefault;
            return new DesktopAppSession(
                options, workingRoot, dataDirectory, markerPath, process, application, automation,
                activationStartInfo, mainWindow, handle, isMinimizedLaunch: false
            );
        } catch {
            Cleanup(process, application, automation, workingRoot);
            throw;
        }
    }

    /// <summary>
    /// 啟動以最小化顯示（縮到工作列或系統匣）的受測 App，等待初次顯示完成。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 讓 App 以最小化啟動的命令列參數（例如 <c>--start-minimized</c>）由呼叫端放在
    /// <see cref="DesktopAppLaunchOptions.Arguments" />，本方法不自行加入。
    /// </para>
    /// <para>
    /// 返回時介面尚未繪製，啟動完成標記也尚未寫入；操作介面之前呼叫 <see cref="RestoreMainWindow" />。
    /// 受測 App 必須使用 <c>DesktopKit.Hosting</c> 0.3.0 以上的入口。
    /// </para>
    /// </remarks>
    /// <param name="options">啟動選項。</param>
    /// <returns>工作階段。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException"><paramref name="options" /> 的值不合法。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="options" /> 的時間設定不大於零，或超過上限。</exception>
    /// <exception cref="FileNotFoundException">執行檔不存在。</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">執行檔不是有效的 Windows 程式，或沒有執行權限而無法啟動處理序。</exception>
    /// <exception cref="InvalidOperationException">
    /// 受測 App 顯示了一般視窗而沒有以最小化啟動，在初次顯示完成之前或剛完成之後就結束，或寫入的訊號無法辨識。
    /// </exception>
    /// <exception cref="TimeoutException">
    /// 在 <see cref="DesktopAppLaunchOptions.StartupTimeout" /> 內沒有收到初次顯示完成訊號。
    /// </exception>
    public static DesktopAppSession LaunchMinimized(DesktopAppLaunchOptions options) {
        (string workingRoot, string dataDirectory, string markerPath) = PrepareDirectories(options);
        string signalPath = markerPath + PresentationSignal.PathSuffix;

        Process? process = null;
        FlaUI.Core.Application? application = null;
        UIA3Automation? automation = null;
        try {
            ProcessStartInfo startInfo = DesktopAppStartInfoFactory.Create(options, dataDirectory, markerPath);
            ProcessStartInfo activationStartInfo = DesktopAppStartInfoFactory.CreateForActivation(startInfo);

            process = StartProcess(startInfo);
            Process started = process;

            StartupMarkerWaitResult result = StartupMarkerWaiter.Wait(
                signalPath,
                () => started.HasExited,
                options.StartupTimeout,
                options.PollInterval,
                TimeProvider.System
            );

            switch (result) {
                case StartupMarkerWaitResult.Exited:
                    throw new InvalidOperationException(
                        $"受測 App 在初次顯示完成之前就結束了，結束碼 {TryGetExitCode(started)}。可能已有同一個 App 的執行個體在執行。"
                    );
                case StartupMarkerWaitResult.TimedOut:
                    throw new TimeoutException(
                        $"受測 App 在 {options.StartupTimeout} 內沒有寫入初次顯示完成訊號。受測 App 須使用 0.3.0 以上的 DesktopKit.Hosting 入口。"
                    );
            }

            PresentationSignal signal = ReadSignal(signalPath);
            if (signal.State == DesktopWindowState.Visible) {
                throw new InvalidOperationException("受測 App 沒有以最小化啟動，而是顯示了一般視窗。請確認啟動參數。");
            }

            application = Attach(started, "初次顯示完成訊號");
            automation = new UIA3Automation();
            return new DesktopAppSession(
                options, workingRoot, dataDirectory, markerPath, process, application, automation,
                activationStartInfo, mainWindow: null, signal.WindowHandle, isMinimizedLaunch: true
            ) {
                hasBeenShown = signal.HasBeenShown
            };
        } catch {
            Cleanup(process, application, automation, workingRoot);
            throw;
        }
    }

    /// <summary>
    /// 還原主視窗，等到視窗可見、介面完成第一次繪製且 <see cref="MainWindow" /> 可用。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 視窗最小化時直接還原。視窗隱藏時，以同一個執行檔與環境變數、不帶命令列參數啟動第二個執行個體，
    /// 由受測 App 的單一執行個體機制還原，與使用者再次開啟 App 相同；第二個處理序在本方法返回前結束。
    /// 受測 App 必須使用內建的單一執行個體，且啟用要求會還原主視窗，隱藏的視窗才能以本方法還原。
    /// 停用或取代單一執行個體或啟用要求的處理，以及 <see cref="DesktopAppLaunchOptions.ExecutablePath" />
    /// 指向 <c>dotnet.exe</c> 並以參數傳入組件路徑時，都不符合此條件。
    /// </para>
    /// <para>
    /// 視窗原本就可見時不重複還原，只等待第一次繪製。
    /// </para>
    /// <para>
    /// <paramref name="timeout" /> 限制等待主視窗就緒的時間。就緒之後等待第二個處理序結束的時間不計入，
    /// 第二個處理序沒有自行結束時最多約再等 10 秒。
    /// </para>
    /// </remarks>
    /// <param name="timeout">逾時時間；<see langword="null" /> 時為 <see cref="DesktopAppLaunchOptions.StartupTimeout" />。</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout" /> 不大於零。</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">無法啟動第二個執行個體。</exception>
    /// <exception cref="InvalidOperationException">
    /// 受測處理序已結束、工作階段已釋放或主視窗已關閉，或主視窗已還原但無法確認第二個處理序已結束。
    /// </exception>
    /// <exception cref="TimeoutException">逾時仍沒有完成還原。</exception>
    public void RestoreMainWindow(TimeSpan? timeout = null) {
        if (timeout is not null) {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout.Value, TimeSpan.Zero, nameof(timeout));
        }

        DesktopWindowState state = MainWindowState;
        TimeSpan effectiveTimeout = timeout ?? options.StartupTimeout;
        long startTimestamp = TimeProvider.System.GetTimestamp();
        Process? activation = null;
        try {
            if (state == DesktopWindowState.Minimized) {
                NativeWindows.Restore(ResolveMainWindowHandle());
            } else if (state == DesktopWindowState.Hidden) {
                // 由外部對 WPF 視窗呼叫 ShowWindow 會使 WPF 的狀態與實際不一致，隱藏的視窗交給 App 自己顯示。
                activation = StartProcess(activationStartInfo);
            }

            while (true) {
                TimeSpan remaining = GetRemainingTimeout(effectiveTimeout, TimeProvider.System.GetElapsedTime(startTimestamp));
                if (IsMainWindowReady(remaining)) {
                    break;
                }

                if (process.HasExited) {
                    throw new InvalidOperationException($"受測 App 在還原主視窗期間結束，結束碼 {TryGetExitCode(process)}。");
                }

                if (remaining <= TimeSpan.Zero) {
                    throw new TimeoutException($"在 {effectiveTimeout} 內沒有完成主視窗的還原。");
                }

                Thread.Sleep(remaining < options.PollInterval ? remaining : options.PollInterval);
            }
        } catch {
            // 還原失敗時直接結束第二個執行個體，保留原本的例外。
            if (activation is not null) {
                _ = EndActivationProcess(activation, 0);
            }

            throw;
        }

        // 還原成功時第二個執行個體正在結束，給它時間自行結束。
        if (activation is not null && !EndActivationProcess(activation, ProcessExitWaitMilliseconds)) {
            throw new InvalidOperationException("主視窗已還原，但無法確認用來還原的第二個處理序已結束。");
        }
    }

    /// <summary>
    /// 在主視窗之下依名稱與控制項型別等待元素出現。
    /// </summary>
    /// <param name="name">元素名稱。</param>
    /// <param name="controlType">控制項型別。</param>
    /// <param name="timeout">逾時時間；<see langword="null" /> 時為 20 秒。</param>
    /// <returns>找到的元素。</returns>
    /// <exception cref="ArgumentException"><paramref name="name" /> 為 <see langword="null" /> 或空白。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout" /> 不大於零。</exception>
    /// <exception cref="InvalidOperationException">無法取得 <see cref="MainWindow" />。</exception>
    /// <exception cref="TimeoutException">逾時仍找不到元素。</exception>
    public AutomationElement WaitForElement(string name, ControlType controlType, TimeSpan? timeout = null) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        TimeSpan effectiveTimeout = timeout ?? DefaultElementTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(effectiveTimeout, TimeSpan.Zero, nameof(timeout));
        // 在重試之外取得，視窗隱藏時立即擲出，不被 ignoreException 吞掉而等到逾時。
        Window window = MainWindow;
        AutomationElement? element = Retry.WhileNull(
            () => window.FindFirstDescendant(conditions => conditions.ByName(name).And(conditions.ByControlType(controlType))),
            effectiveTimeout,
            options.PollInterval,
            ignoreException: true
        ).Result;

        return element ?? throw new TimeoutException($"在 {effectiveTimeout} 內找不到名稱為「{name}」的 {controlType} 元素。");
    }

    /// <summary>
    /// 讀取 WebView 內對話框的文字：找到名稱為標題的元素，往上找第一個含確認按鈕的祖先作為容器，回傳容器內所有文字。
    /// </summary>
    /// <param name="title">對話框標題。</param>
    /// <param name="confirmButtonName">確認按鈕的名稱。</param>
    /// <param name="maxDepth">往上尋找容器的最大層數。</param>
    /// <returns>容器內非空白的文字；找不到對話框時為空集合。</returns>
    /// <exception cref="ArgumentException"><paramref name="title" /> 或 <paramref name="confirmButtonName" /> 為 <see langword="null" /> 或空白。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDepth" /> 小於 1。</exception>
    /// <exception cref="InvalidOperationException">無法取得 <see cref="MainWindow" />。</exception>
    public IReadOnlyList<string> GetDialogTexts(string title, string confirmButtonName = "確定", int maxDepth = 8) {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(confirmButtonName);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDepth, 1);

        AutomationElement? titleElement = MainWindow.FindFirstDescendant(conditions => conditions.ByName(title));
        if (titleElement is null) {
            return [];
        }

        AutomationElement? current = titleElement;
        for (int depth = 0; depth < maxDepth && current is not null; depth++) {
            current = current.Parent;
            if (current is null) {
                break;
            }

            AutomationElement? button = current.FindFirstDescendant(
                conditions => conditions.ByName(confirmButtonName).And(conditions.ByControlType(ControlType.Button))
            );
            if (button is null) {
                continue;
            }

            return [.. current
                .FindAllDescendants(conditions => conditions.ByControlType(ControlType.Text))
                .Select(element => element.Name)
                .Where(text => !string.IsNullOrWhiteSpace(text))];
        }

        return [];
    }

    /// <summary>
    /// 關閉主視窗並等待處理序結束。
    /// </summary>
    /// <param name="timeout">逾時時間；<see langword="null" /> 時為 <see cref="DesktopAppLaunchOptions.ShutdownTimeout" />。</param>
    /// <returns>
    /// 處理序在逾時內結束則為 <see langword="true" />；否則為 <see langword="false" />。
    /// 以 <see cref="LaunchMinimized" /> 啟動且主視窗隱藏時沒有可關閉的視窗，立即回傳 <see langword="false" />。
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout" /> 不大於零。</exception>
    public bool CloseAndWaitForExit(TimeSpan? timeout = null) {
        if (timeout is not null) {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout.Value, TimeSpan.Zero, nameof(timeout));
        }

        if (HasExited) {
            return true;
        }

        if (isMinimizedLaunch && !HasShownWindow()) {
            return false;
        }

        try {
            (isMinimizedLaunch ? Volatile.Read(ref mainWindow) ?? AcquireMainWindow() : MainWindow).Close();
        } catch (Exception exception) when (exception is not OutOfMemoryException) {
            // 視窗在關閉途中消失時 UIA 會擲例外，以處理序是否結束判定。
        }

        TimeSpan effectiveTimeout = timeout ?? options.ShutdownTimeout;
        return Retry.WhileFalse(() => HasExited, effectiveTimeout, options.PollInterval, ignoreException: true).Success;
    }

    /// <summary>
    /// 擷取整個畫面並存成 PNG。
    /// </summary>
    /// <remarks>
    /// 影像包含畫面上的所有內容，其中可能有使用者其他視窗的資料，保存或上傳截圖（例如 CI 產出物）可能外洩隱私。
    /// 只需要受測 App 的畫面時，改用 <see cref="CaptureWindow" />。
    /// </remarks>
    /// <param name="name">截圖名稱，不合法的檔名字元會換成底線。</param>
    /// <returns>PNG 的完整路徑。</returns>
    /// <exception cref="ArgumentException"><paramref name="name" /> 為 <see langword="null" /> 或空白。</exception>
    public string CaptureScreen(string name) {
        string path = CreateScreenshotPath(name);
        using CaptureImage image = Capture.Screen();
        image.ToFile(path);
        return path;
    }

    /// <summary>
    /// 只擷取受測 App 的主視窗並存成 PNG。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 影像取自主視窗自己的內容（含 WebView2），蓋在上面的其他視窗不會出現在影像中。看不見的調整大小邊框與系統繪製的外框線
    /// 依系統提供的資訊裁切，取不到資訊時保留；Windows 11 之前影像邊緣可能保留外框線。尺寸為實際像素。存放位置與檔名規則與 <see cref="CaptureScreen" /> 相同。
    /// </para>
    /// <para>
    /// 只涵蓋主視窗；原生檔案對話框、訊息方塊等獨立的視窗不在影像內。
    /// </para>
    /// <para>
    /// 受測 App 應宣告每螢幕 DPI 感知（PerMonitorV2），否則所在螢幕的縮放與系統 DPI 不同時，影像可能不完整。
    /// </para>
    /// </remarks>
    /// <param name="name">截圖名稱，不合法的檔名字元會換成底線。</param>
    /// <returns>PNG 的完整路徑。</returns>
    /// <exception cref="ArgumentException"><paramref name="name" /> 為 <see langword="null" /> 或空白。</exception>
    /// <exception cref="InvalidOperationException">
    /// 受測處理序已結束或工作階段已釋放，啟動時沒有取得主視窗的控制代碼，主視窗已關閉、隱藏、最小化或在 5 秒內沒有回應，或系統無法取得視窗內容。
    /// </exception>
    public string CaptureWindow(string name) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (Volatile.Read(ref isDisposed) == 1 || process.HasExited) {
            throw new InvalidOperationException("受測處理序已結束或工作階段已釋放，無法擷取主視窗。");
        }

        nint handle = ResolveMainWindowHandle();
        if (handle == 0) {
            throw new InvalidOperationException(isMinimizedLaunch
                ? "視窗已隱藏（例如縮到系統匣啟動後尚未顯示），無法擷取。請先呼叫 RestoreMainWindow。"
                : "啟動時沒有取得主視窗的控制代碼，無法擷取。");
        }

        using Bitmap image = WindowCapture.Capture(handle, process.Id);
        string path = CreateScreenshotPath(name);
        image.Save(path, ImageFormat.Png);
        return path;
    }

    /// <summary>
    /// 結束受測處理序並清理暫存目錄。處理序未結束時先嘗試關閉，仍未結束則強制結束整個處理序樹；不擲出例外。
    /// </summary>
    public void Dispose() {
        if (Interlocked.Exchange(ref isDisposed, 1) == 1) {
            return;
        }

        try {
            if (!HasExited) {
                CloseAndWaitForExit();
            }
        } catch (Exception) {
            // 清理不擲出。
        }

        Cleanup(process, Application, Automation, WorkingRoot);
    }

    private void ThrowIfProcessGone() {
        if (Volatile.Read(ref isDisposed) == 1 || process.HasExited) {
            throw new InvalidOperationException("受測處理序已結束或工作階段已釋放。");
        }
    }

    // 最小化啟動到系統匣時還沒有控制代碼，App 在控制代碼建立後重寫訊號檔，此處重讀取得，不經 UIA。
    private nint ResolveMainWindowHandle() {
        nint handle = Volatile.Read(ref mainWindowHandle);
        if (handle != 0 || !isMinimizedLaunch) {
            return handle;
        }

        PresentationSignal? signal = TryReadSignal(MarkerPath + PresentationSignal.PathSuffix);
        handle = signal?.WindowHandle ?? 0;
        // 只認受測處理序自己的視窗：受測 App 停用單一執行個體時，第二個執行個體會覆寫同一個訊號檔。
        if (handle == 0 || NativeWindows.GetState(handle, process.Id) is null) {
            return 0;
        }

        if (signal!.HasBeenShown) {
            hasBeenShown = true;
        }

        nint previous = Interlocked.CompareExchange(ref mainWindowHandle, handle, 0);
        return previous != 0 ? previous : handle;
    }

    // 讀不到或內容不完整時視為尚未取得，下次查詢再讀。
    internal static PresentationSignal? TryReadSignal(string path) {
        try {
            // 允許 App 同時以搬移覆寫訊號檔。
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using MemoryStream content = new();
            stream.CopyTo(content);
            return PresentationSignal.Parse(content.ToArray());
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException) {
            return null;
        }
    }

    // 主視窗曾經顯示且目前沒有隱藏。
    private bool HasShownWindow() {
        nint handle = ResolveMainWindowHandle();
        if (handle == 0 || NativeWindows.GetState(handle, process.Id) is not { } state || state == DesktopWindowState.Hidden) {
            return false;
        }

        hasBeenShown = true;
        return true;
    }

    private Window AcquireMainWindow() {
        if (!HasShownWindow() && !hasBeenShown) {
            throw new InvalidOperationException("主視窗隱藏且尚未顯示過，無法取得。請先呼叫 RestoreMainWindow。");
        }

        Window window = Automation.FromHandle(ResolveMainWindowHandle()).AsWindow();
        return Interlocked.CompareExchange(ref mainWindow, window, null) ?? window;
    }

    // 只認受測處理序自己的視窗與標記：受測 App 停用單一執行個體時，第二個執行個體會寫入同一個標記檔。
    private bool IsMainWindowReady(TimeSpan remaining) {
        nint handle = ResolveMainWindowHandle();
        if (handle == 0
            || NativeWindows.GetState(handle, process.Id) != DesktopWindowState.Visible
            || !IsMarkerFromProcess()
        ) {
            return false;
        }

        hasBeenShown = true;
        if (Volatile.Read(ref mainWindow) is not null) {
            return true;
        }

        // UIA 呼叫需要視窗回應，且不受本方法的時限控制，視窗有回應時才取得。
        if (!NativeWindows.IsResponding(handle, remaining)) {
            return false;
        }

        try {
            return AcquireMainWindow() is not null;
        } catch (Exception exception) when (exception is not OutOfMemoryException) {
            // UIA 可能在視窗剛顯示時尚未就緒，下一輪再試。
            return false;
        }
    }

    private bool IsMarkerFromProcess() {
        if (!File.Exists(MarkerPath)) {
            return false;
        }

        try {
            return IsMarkerOwnedBy(File.ReadAllBytes(MarkerPath), process.Id);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return false;
        }
    }

    // 標記內容沒有可辨識的數字 processId 時（非 DesktopKit 入口寫入），以檔案存在為準。
    internal static bool IsMarkerOwnedBy(ReadOnlyMemory<byte> content, int processId) {
        try {
            using JsonDocument document = JsonDocument.Parse(content);
            return document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("processId", out JsonElement value)
                || value.ValueKind != JsonValueKind.Number
                || !value.TryGetInt32(out int owner)
                || owner == processId;
        } catch (JsonException) {
            return true;
        }
    }

    private static (string WorkingRoot, string DataDirectory, string MarkerPath) PrepareDirectories(DesktopAppLaunchOptions options) {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        string executable = Path.GetFullPath(options.ExecutablePath);
        if (!File.Exists(executable)) {
            throw new FileNotFoundException("找不到受測 App 的執行檔。", executable);
        }

        string workingRoot = Path.Combine(Path.GetTempPath(), options.TemporaryRootName, Guid.NewGuid().ToString("N"));
        string dataDirectory = Path.Combine(workingRoot, "data");
        Directory.CreateDirectory(dataDirectory);
        return (workingRoot, dataDirectory, Path.Combine(workingRoot, "startup-marker.json"));
    }

    // 自行啟動並保留 Process 物件供讀取結束碼；不交給 FlaUI，其 Application 只用處理序識別碼附加，會持有自己的 Process 物件。
    private static Process StartProcess(ProcessStartInfo startInfo) {
        return Process.Start(startInfo)
            ?? throw new InvalidOperationException("無法啟動受測 App 的處理序。");
    }

    // FlaUI 的 Attach 會讀取處理序的主模組，處理序已結束時擲例外，因此在啟動完成之後才附加。
    private static FlaUI.Core.Application Attach(Process started, string signalName) {
        try {
            return FlaUI.Core.Application.Attach(started.Id);
        } catch (Exception exception) when (started.HasExited) {
            throw new InvalidOperationException(
                $"受測 App 在{signalName}出現之後隨即結束，結束碼 {TryGetExitCode(started)}。",
                exception
            );
        }
    }

    // 訊號檔以搬移完成寫入，仍可能短暫被防毒軟體等程式占用。
    private static PresentationSignal ReadSignal(string path) {
        const int MaxAttempts = 20;
        for (int attempt = 1; ; attempt++) {
            try {
                return PresentationSignal.Parse(File.ReadAllBytes(path));
            } catch (Exception exception) when (attempt < MaxAttempts && exception is IOException or UnauthorizedAccessException) {
                Thread.Sleep(100);
            }
        }
    }

    // 回傳是否已確認處理序結束。
    private static bool EndActivationProcess(Process activation, int gracePeriodMilliseconds) {
        try {
            if (activation.WaitForExit(gracePeriodMilliseconds)) {
                return true;
            }

            activation.Kill(entireProcessTree: true);
            return activation.WaitForExit(ProcessExitWaitMilliseconds);
        } catch (Exception) {
            // 處理序在結束途中消失或沒有權限時，以目前是否已結束為準。
            return TryGetExitCode(activation) is not null;
        } finally {
            activation.Dispose();
        }
    }

    private string CreateScreenshotPath(string name) {
        string directory = options.ScreenshotDirectory
            ?? Path.Combine(Path.GetTempPath(), options.TemporaryRootName, "screenshots");
        string path = ScreenshotPaths.Create(directory, name, DateTimeOffset.Now);
        Directory.CreateDirectory(directory);
        return path;
    }

    private static void Cleanup(Process? process, FlaUI.Core.Application? application, UIA3Automation? automation, string workingRoot) {
        try {
            if (process is not null && !process.HasExited) {
                process.Kill(entireProcessTree: true);

                // 等待處理序真正結束，使接下來刪除暫存目錄時檔案不再被占用。
                process.WaitForExit(ProcessExitWaitMilliseconds);
            }
        } catch (Exception) {
            // 處理序已結束或無權限時忽略。
        }

        try {
            automation?.Dispose();
        } catch (Exception) {
            // 清理不擲出。
        }

        try {
            application?.Dispose();
        } catch (Exception) {
            // 清理不擲出。
        }

        try {
            process?.Dispose();
        } catch (Exception) {
            // 清理不擲出。
        }

        DirectoryCleanup.TryDelete(workingRoot);
    }

    // 啟動時限扣掉等待標記已耗用的時間之後的剩餘時間；已用盡時為零。
    internal static TimeSpan GetRemainingTimeout(TimeSpan startupTimeout, TimeSpan elapsed) {
        TimeSpan remaining = startupTimeout - elapsed;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    internal static int? TryGetExitCode(Process process) {
        try {
            return process.HasExited ? process.ExitCode : null;
        } catch (Exception) {
            return null;
        }
    }
}
