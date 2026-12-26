using System.IO;
using System.Text.Json;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Sample.Simulation;

/// <summary>
/// 集中示範系統服務（對話框、剪貼簿、通知、外部啟動、開機自動啟動、作業期間不睡眠）的狀態與動作，
/// 以文字欄位保存最近一次結果並通知示範頁更新，由 <c>App</c> 與 <c>MainWindow</c> 設定需要視窗的部分。
/// </summary>
public sealed class SampleSystemServices {
    /// <summary>
    /// 示範用的作業鍵，主視窗以同一個鍵建立 <see cref="SleepPreventionGuard" />。
    /// </summary>
    public const string SleepKey = "sample-sleep";

    private const string StartupFileName = "startup.json";
    private const string ProjectUrl = "https://github.com/CloudyWing/DesktopKit";
    private static readonly TimeSpan SleepOperationDuration = TimeSpan.FromSeconds(15);

    private readonly IFileDialogService files;
    private readonly IMultiFileDialogService multiFiles;
    private readonly IFileLauncher fileLauncher;
    private readonly IClipboardService clipboard;
    private readonly IExternalLauncher launcher;
    private readonly IBusyCoordinator busyCoordinator;
    private readonly UserDataDirectory dataDirectory;
    private readonly AtomicFileStore store;
    private readonly SampleDistributionSimulation distribution;
    private readonly Lock selectionGate = new();
    private IStartupRegistration startup;
    private volatile string fileResult = "尚未操作";
    private volatile IReadOnlyList<string> pickedFiles = [];
    private volatile FileDropResult? dropResult;
    private volatile bool isDropDisabled;
    private volatile string? selectedFile;
    private volatile string fileLaunchResult = "尚未操作";
    private volatile string clipboardResult = "尚未操作";
    private volatile string notificationResult = "尚未操作";
    private volatile string launchResult = "尚未操作";
    private volatile string? startupErrorText;
    private volatile bool isStartupSaving;
    private volatile bool startMinimized = true;
    private volatile int startupStateCache = -1;
    private volatile bool isSleepOperationRunning;
    private IUserNotificationService? notifications;
    private Func<bool>? isPreventingSleep;

    /// <summary>
    /// 初始化 <see cref="SampleSystemServices" /> 類別的新執行個體。
    /// </summary>
    /// <param name="files">檔案對話框服務。</param>
    /// <param name="multiFiles">多選檔案對話框服務。</param>
    /// <param name="fileLauncher">檔案啟動服務。</param>
    /// <param name="clipboard">剪貼簿服務。</param>
    /// <param name="launcher">外部啟動服務。</param>
    /// <param name="busyCoordinator">忙碌狀態協調器。</param>
    /// <param name="dataDirectory">使用者資料目錄。</param>
    /// <param name="store">原子檔案儲存。</param>
    /// <param name="distribution">發行版本模擬狀態。</param>
    public SampleSystemServices(
        IFileDialogService files,
        IMultiFileDialogService multiFiles,
        IFileLauncher fileLauncher,
        IClipboardService clipboard,
        IExternalLauncher launcher,
        IBusyCoordinator busyCoordinator,
        UserDataDirectory dataDirectory,
        AtomicFileStore store,
        SampleDistributionSimulation distribution
    ) {
        this.files = files;
        this.multiFiles = multiFiles;
        this.fileLauncher = fileLauncher;
        this.clipboard = clipboard;
        this.launcher = launcher;
        this.busyCoordinator = busyCoordinator;
        this.dataDirectory = dataDirectory;
        this.store = store;
        this.distribution = distribution;
        distribution.Changed += (_, _) => RaiseChanged();

        if (WindowsPackageIdentity.Current.HasIdentity) {
            // MSIX 版的 StartupTask 不能帶命令列參數，「啟動時最小化」由範例自己保存。
            startMinimized = LoadStartMinimized();
            startup = CreateStartupRegistration(startMinimized);
            return;
        }

        startup = CreateStartupRegistration(startMinimized);

        // 範例不另存「啟動時最小化」，以登錄中既有的命令列還原上次的選擇。Run 機碼的讀取同步完成。
        StartupRegistrationState state = startup.GetStateAsync().GetAwaiter().GetResult();
        if (state == StartupRegistrationState.RegisteredWithDifferentCommand) {
            IStartupRegistration withoutMinimized = CreateStartupRegistration(false);
            if (withoutMinimized.GetStateAsync().GetAwaiter().GetResult() == StartupRegistrationState.Registered) {
                startMinimized = false;
                startup = withoutMinimized;
                state = StartupRegistrationState.Registered;
            }
        }

        startupStateCache = (int)state;
    }

    /// <summary>
    /// 在任何結果改變時發生，可能在任何執行緒觸發。
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>
    /// 取得最近一次檔案對話框的結果。
    /// </summary>
    public string FileResult => fileResult;

    /// <summary>
    /// 取得最近一次多選的檔案路徑；取消或尚未多選時為空清單。
    /// </summary>
    public IReadOnlyList<string> PickedFiles => pickedFiles;

    /// <summary>
    /// 取得最近一次拖放的結果；尚未拖放時為 <see langword="null" />。
    /// </summary>
    public FileDropResult? DropResult => dropResult;

    /// <summary>
    /// 取得或設定一個值，用以指出拖放區是否停用。
    /// </summary>
    public bool IsDropDisabled {
        get => isDropDisabled;
        set {
            isDropDisabled = value;
            RaiseChanged();
        }
    }

    /// <summary>
    /// 取得最近一次選取或拖入的檔案；取消選取時為 <see langword="null" />。
    /// </summary>
    public string? SelectedFile => selectedFile;

    /// <summary>
    /// 取得最近一次檔案開啟或選取的結果。
    /// </summary>
    public string FileLaunchResult => fileLaunchResult;

    /// <summary>
    /// 取得最近一次剪貼簿操作的結果。
    /// </summary>
    public string ClipboardResult => clipboardResult;

    /// <summary>
    /// 取得最近一次通知相關的結果。
    /// </summary>
    public string NotificationResult => notificationResult;

    /// <summary>
    /// 取得最近一次外部啟動的結果。
    /// </summary>
    public string LaunchResult => launchResult;

    /// <summary>
    /// 取得 15 秒的示範作業是否進行中。
    /// </summary>
    public bool IsSleepOperationRunning => isSleepOperationRunning;

    /// <summary>
    /// 取得目前是否阻止系統睡眠。
    /// </summary>
    public bool IsPreventingSleep => isPreventingSleep?.Invoke() ?? false;

    /// <summary>
    /// 取得目前的工作目錄。
    /// </summary>
    public string WorkingDirectory => Environment.CurrentDirectory;

    /// <summary>
    /// 取得視窗位置檔的完整路徑。
    /// </summary>
    public string PlacementFilePath => Path.Combine(dataDirectory.FullPath, "window.json");

    /// <summary>
    /// 取得開機自動啟動是否已加入，且登錄的命令與目前程式相同。
    /// </summary>
    public bool IsStartupEnabled => GetStartupState() is StartupRegistrationState.Registered or StartupRegistrationState.EnabledByPolicy;

    /// <summary>
    /// 取得是否無法判斷開機自動啟動的狀態；顯示的原因文字由設定頁依介面語言提供。
    /// </summary>
    public bool IsStartupStateUnknown => GetStartupState() == StartupRegistrationState.Unknown;

    /// <summary>
    /// 取得開機自動啟動被使用者或系統管理原則控制時的來源；沒有被控制時為 <see langword="null" />。
    /// </summary>
    public StartupDisabledBy? StartupDisabledSource => GetStartupState() switch {
        StartupRegistrationState.DisabledByUser => StartupDisabledBy.User,
        StartupRegistrationState.DisabledByPolicy or StartupRegistrationState.EnabledByPolicy => StartupDisabledBy.Policy,
        _ => null
    };

    /// <summary>
    /// 取得是否已有開機自動啟動項目、但命令與目前程式不同；顯示的警告文字由設定頁依介面語言提供。
    /// </summary>
    public bool IsStartupCommandDifferent => GetStartupState() == StartupRegistrationState.RegisteredWithDifferentCommand;

    /// <summary>
    /// 取得最近一次變更開機自動啟動失敗的訊息；沒有失敗時為 <see langword="null" />。
    /// </summary>
    public string? StartupErrorText => startupErrorText;

    /// <summary>
    /// 取得是否正在保存開機自動啟動設定。
    /// </summary>
    public bool IsStartupSaving => isStartupSaving;

    /// <summary>
    /// 取得開機自動啟動時是否以最小化狀態啟動。
    /// </summary>
    public bool StartMinimized => startMinimized;

    /// <summary>
    /// 由主視窗設定通知服務與目前是否阻止睡眠的查詢，並訂閱通知點擊。
    /// </summary>
    /// <param name="notificationService">通知服務。</param>
    /// <param name="preventingSleep">查詢目前是否阻止睡眠。</param>
    public void Attach(IUserNotificationService notificationService, Func<bool> preventingSleep) {
        notifications = notificationService;
        isPreventingSleep = preventingSleep;
        notificationService.Clicked += (_, e) => SetNotificationResult($"收到通知點擊，資料：{e.Data}");
    }

    /// <summary>
    /// 顯示開啟檔案對話框。
    /// </summary>
    public async Task PickFileAsync() {
        string? path = await files.PickFileAsync(new FilePickerOptions {
            Title = "選擇檔案",
            Filters = [new FileTypeFilter {
                Description = "JSON 檔案",
                Extensions = [".json"]
            }, new FileTypeFilter {
                Description = "所有檔案",
                Extensions = []
            }]
        });
        SelectFile(path);
        SetFileResult(path);
    }

    /// <summary>
    /// 顯示可多選的開啟檔案對話框。
    /// </summary>
    public async Task PickFilesAsync() {
        IReadOnlyList<string> paths = await multiFiles.PickFilesAsync(new FilePickerOptions { Title = "選取多個檔案" });
        pickedFiles = paths;
        SelectFile(paths.Count > 0 ? paths[0] : null);
        fileResult = paths.Count == 0 ? "已取消" : $"已選取 {paths.Count} 個檔案";
        RaiseChanged();
    }

    /// <summary>
    /// 顯示選取資料夾對話框。
    /// </summary>
    public async Task PickFolderAsync() {
        SetFileResult(await files.PickFolderAsync(new FolderPickerOptions { Title = "選擇資料夾" }));
    }

    /// <summary>
    /// 顯示另存新檔對話框。
    /// </summary>
    /// <param name="isOverwritePromptEnabled">
    /// 若要在選到既有檔案時詢問是否取代，則為 <see langword="true" />；否則為 <see langword="false" />。
    /// </param>
    public async Task PickSaveFileAsync(bool isOverwritePromptEnabled = true) {
        SetFileResult(await files.PickSaveFileAsync(new SaveFilePickerOptions {
            Title = "另存新檔",
            Filters = [new FileTypeFilter { Description = "JSON 檔案", Extensions = [".json"] }],
            SuggestedFileName = "sample.json",
            DefaultExtension = ".json",
            IsOverwritePromptEnabled = isOverwritePromptEnabled
        }));
    }

    /// <summary>
    /// 5 秒後從背景執行緒顯示開啟檔案對話框，示範呼叫端不在 UI 執行緒也能使用。
    /// </summary>
    public async Task PickFileFromBackgroundAsync() {
        SetFileResult("5 秒後開啟");
        await Task.Run(async () => {
            await Task.Delay(TimeSpan.FromSeconds(5));
            await PickFileAsync();
        });
    }

    /// <summary>
    /// 複製一段文字到剪貼簿。
    /// </summary>
    public async Task CopyTextAsync() {
        SetClipboardResult(await clipboard.TrySetTextAsync("DesktopKit 範例文字") ? "已複製" : "複製失敗，請稍後再試");
    }

    /// <summary>
    /// 複製空字串到剪貼簿，用來確認空字串的行為。
    /// </summary>
    public async Task CopyEmptyAsync() {
        SetClipboardResult(await clipboard.TrySetTextAsync("") ? "已複製" : "複製失敗，請稍後再試");
    }

    /// <summary>
    /// 讀取剪貼簿的文字。
    /// </summary>
    public async Task ReadTextAsync() {
        string? text = await clipboard.TryGetTextAsync();
        SetClipboardResult(text is null ? "目前沒有可讀取的文字" : $"已讀取：{text}");
    }

    /// <summary>
    /// 顯示一則帶資料的通知。
    /// </summary>
    public void ShowNotification() {
        if (notifications is null) {
            return;
        }

        bool shown = notifications.TryShow(new UserNotification("DesktopKit Sample", "這是一則帶資料的通知，請點擊它。") {
            Data = $"sample-{DateTime.Now:HHmmss}"
        });
        SetNotificationResult(shown ? "已送出通知，請點擊它" : "通知沒有顯示");
    }

    /// <summary>
    /// 開啟專案網址。
    /// </summary>
    public async Task OpenProjectUrlAsync() {
        SetLaunchResult(await launcher.OpenUrlAsync(ProjectUrl));
    }

    /// <summary>
    /// 開啟程式所在的資料夾。
    /// </summary>
    public async Task OpenProgramFolderAsync() {
        SetLaunchResult(await launcher.OpenFolderAsync(AppContext.BaseDirectory));
    }

    /// <summary>
    /// 以系統預設程式開啟選取的檔案。
    /// </summary>
    public async Task OpenSelectedFileAsync() {
        if (selectedFile is { } path) {
            SetFileLaunchResult(path, await fileLauncher.OpenFileAsync(path), "已交給系統開啟");
        }
    }

    /// <summary>
    /// 在檔案總管中選取選取的檔案。
    /// </summary>
    public async Task ShowSelectedFileInFolderAsync() {
        if (selectedFile is { } path) {
            SetFileLaunchResult(path, await fileLauncher.ShowInFolderAsync(path), "已在檔案總管中選取");
        }
    }

    /// <summary>
    /// 開啟含帳號密碼的網址，示範會被拒絕。
    /// </summary>
    public async Task OpenCredentialUrlAsync() {
        SetLaunchResult(await launcher.OpenUrlAsync("https://user:password@example.com"));
    }

    /// <summary>
    /// 開啟不存在的資料夾，示範回報找不到。
    /// </summary>
    public async Task OpenMissingFolderAsync() {
        SetLaunchResult(await launcher.OpenFolderAsync(Path.Combine(Path.GetTempPath(), "desktopkit-missing-" + Guid.NewGuid().ToString("N"))));
    }

    /// <summary>
    /// 開始一個 15 秒的作業，期間阻止系統睡眠。
    /// </summary>
    public async Task StartSleepOperationAsync() {
        if (isSleepOperationRunning) {
            return;
        }

        isSleepOperationRunning = true;
        RaiseChanged();
        try {
            await using IOperationLease lease = await busyCoordinator.BeginOperationAsync(new BusyOperationOptions { Key = SleepKey });
            await Task.Delay(SleepOperationDuration, lease.CancellationToken);
        } catch (OperationCanceledException) {
            // 協調器停止接受作業時作業被取消，示範只需結束即可。
        } finally {
            isSleepOperationRunning = false;
            RaiseChanged();
        }
    }

    /// <summary>
    /// 重新讀取開機自動啟動的狀態；MSIX 版在使用者於 Windows 設定變更後，進入設定頁時呼叫以取得最新狀態。
    /// </summary>
    /// <returns>表示作業的工作。</returns>
    public async Task RefreshStartupStateAsync() {
        startupStateCache = (int)await startup.GetStateAsync();
        RaiseChanged();
    }

    /// <summary>
    /// 啟用或關閉開機自動啟動，保存期間 <see cref="IsStartupSaving" /> 為 <see langword="true" />，失敗時設定 <see cref="StartupErrorText" />。
    /// </summary>
    /// <param name="enabled">要加入時為 <see langword="true" />，要移除時為 <see langword="false" />。</param>
    /// <returns>表示作業的工作。</returns>
    public async Task SetStartupEnabledAsync(bool enabled) {
        isStartupSaving = true;
        startupErrorText = null;
        RaiseChanged();

        // 登錄寫入很快完成，加上短暫延遲讓示範頁看得到「正在保存設定…」。
        await Task.Delay(TimeSpan.FromMilliseconds(400));
        startupErrorText = await ChangeStartupAsync(enabled);
        isStartupSaving = false;
        RaiseChanged();
    }

    /// <summary>
    /// 設定開機自動啟動時是否以最小化狀態啟動；已啟用開機自動啟動時，立即以新的啟動參數改寫。
    /// </summary>
    /// <param name="value">要最小化啟動時為 <see langword="true" />。</param>
    /// <returns>表示作業的工作。</returns>
    public async Task SetStartMinimizedAsync(bool value) {
        if (value == startMinimized) {
            return;
        }

        bool wasEnabled = IsStartupEnabled;
        startMinimized = value;
        startup = CreateStartupRegistration(value);
        if (WindowsPackageIdentity.Current.HasIdentity) {
            // 先清除上一次的錯誤文字，保存失敗時由 SaveStartMinimizedAsync 設定新的錯誤文字。
            startupErrorText = null;
            await SaveStartMinimizedAsync(value);
        } else {
            startupErrorText = wasEnabled ? await ChangeStartupAsync(true) : null;
        }

        RaiseChanged();
    }

    private static IStartupRegistration CreateStartupRegistration(bool startMinimized) {
        return StartupRegistrations.Create(
            WindowsPackageIdentity.Current,
            new StartupRegistrationOptions {
                ValueName = "DesktopKit.Sample",
                Arguments = startMinimized ? ["--start-minimized"] : []
            }
        );
    }

    private StartupRegistrationState GetStartupState() {
        if (distribution.SimulateStartupDisabledByUser) {
            return StartupRegistrationState.DisabledByUser;
        }

        int cached = startupStateCache;
        return cached >= 0 ? (StartupRegistrationState)cached : StartupRegistrationState.Unknown;
    }

    private async Task<string?> ChangeStartupAsync(bool enable) {
        try {
            StartupRegistrationState state = enable ? await startup.EnableAsync() : await startup.DisableAsync();
            if (state == StartupRegistrationState.Unknown) {
                // 失敗時 Unknown 不代表目前的設定，重新讀取實際狀態讓畫面維持正確。
                startupStateCache = (int)await startup.GetStateAsync();
                return enable ? "無法啟用開機自動啟動，請稍後再試。" : "無法關閉開機自動啟動，請稍後再試。";
            }

            startupStateCache = (int)state;
            return null;
        } catch (InvalidOperationException) {
            return "無法啟用開機自動啟動，請改用建置輸出的程式檔案開啟。";
        }
    }

    private bool LoadStartMinimized() {
        try {
            FileReadResult read = store.Read(StartupFileName);
            ConfigReadResult<bool> result = read.Parse(content => JsonSerializer.Deserialize<StartupPreference>(content)?.StartMinimized ?? true);
            return result.Status == ConfigReadStatus.Loaded ? result.Value : true;
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return true;
        }
    }

    private async Task SaveStartMinimizedAsync(bool value) {
        try {
            byte[] content = JsonSerializer.SerializeToUtf8Bytes(new StartupPreference(value));
            await store.WriteAsync(StartupFileName, content);
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            startupErrorText = "無法保存「啟動時最小化」的設定，請稍後再試。";
        }
    }

    private sealed record StartupPreference(bool StartMinimized);

    /// <summary>
    /// 記錄拖放區回報的結果。
    /// </summary>
    /// <param name="result">拖放結果。</param>
    public void SetDropResult(FileDropResult result) {
        dropResult = result;
        if (result.Accepted.FirstOrDefault(item => !item.IsFolder) is { } file) {
            SelectFile(file.Path);
        }

        RaiseChanged();
    }

    private void SetFileResult(string? path) {
        pickedFiles = [];
        fileResult = path is null ? "已取消" : $"已選取：{path}";
        RaiseChanged();
    }

    private void SelectFile(string? path) {
        lock (selectionGate) {
            if (selectedFile != path) {
                selectedFile = path;
                fileLaunchResult = "尚未操作";
            }
        }
    }

    private void SetClipboardResult(string result) {
        clipboardResult = result;
        RaiseChanged();
    }

    private void SetNotificationResult(string result) {
        notificationResult = result;
        RaiseChanged();
    }

    private void SetFileLaunchResult(string path, ExternalLaunchStatus status, string startedText) {
        lock (selectionGate) {
            // 等待期間已改選其他檔案時，不把前一個檔案的結果顯示在新的路徑旁。
            if (selectedFile != path) {
                return;
            }

            fileLaunchResult = status switch {
                ExternalLaunchStatus.Started => startedText,
                ExternalLaunchStatus.Rejected => "不允許開啟這個類型的檔案。",
                ExternalLaunchStatus.NotFound => "找不到檔案。",
                _ => "無法開啟檔案。"
            };
        }

        RaiseChanged();
    }

    private void SetLaunchResult(ExternalLaunchStatus status) {
        launchResult = status switch {
            ExternalLaunchStatus.Started => "已開啟",
            ExternalLaunchStatus.Rejected => "已被拒絕",
            ExternalLaunchStatus.NotFound => "找不到資料夾",
            _ => "無法開啟，請稍後再試"
        };
        RaiseChanged();
    }

    private void RaiseChanged() {
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
