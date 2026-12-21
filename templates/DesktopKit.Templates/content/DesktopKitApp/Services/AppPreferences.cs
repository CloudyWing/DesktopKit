using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Hosting;
using CloudyWing.DesktopKit.Wpf;

namespace DesktopKitApp.Services;

/// <summary>
/// 保存關閉行為與啟動時最小化，並讀寫開機自動啟動的設定；MSIX 版使用 StartupTask，其餘使用登錄機碼。
/// </summary>
public sealed class AppPreferences {
    private const string StartMinimizedArgument = "--start-minimized";

    private readonly JsonSettingsStore<AppSettings> store;
    private readonly string appId;
    private AppSettings settings = new();
    private readonly IPackageIdentity packageIdentity;
    private IStartupRegistration startup;
    private StartupRegistrationState startupState = StartupRegistrationState.Unknown;

    public AppPreferences(AtomicFileStore files, DesktopApp desktop) {
        store = new JsonSettingsStore<AppSettings>(files, "settings.json", () => new AppSettings());
        appId = desktop.Options.AppId;
        packageIdentity = desktop.PackageIdentity;

        // 測試資料目錄模式下不寫入真實的登錄，避免自動化測試改動使用者的開機設定。
        IsStartupRegistrationAvailable = !desktop.IsUserDataDirectoryRedirected;
        startup = CreateStartupRegistration(settings.StartMinimized);
    }

    public event Action? Changed;

    public bool IsStartupRegistrationAvailable { get; }

    public CloseBehavior CloseBehavior => settings.CloseBehavior;

    public bool StartMinimized => settings.StartMinimized;

    public StartupRegistrationState StartupState => startupState;

    // 狀態被使用者或系統管理原則鎖定時，App 無法變更，須由使用者到 Windows 設定處理。
    public bool IsStartupLocked => startupState is StartupRegistrationState.DisabledByUser
        or StartupRegistrationState.DisabledByPolicy
        or StartupRegistrationState.EnabledByPolicy;

    public string? CloseBehaviorErrorText { get; private set; }

    public string? StartupErrorText { get; private set; }

    public async Task LoadAsync(CancellationToken cancellationToken = default) {
        JsonSettingsLoadResult<AppSettings> result = await store.LoadAsync(cancellationToken);
        if (result.Value is not null) {
            settings = result.Value;
        } else {
            CloseBehaviorErrorText = "無法讀取設定檔，已改用預設值。";
        }

        startup = CreateStartupRegistration(settings.StartMinimized);
        await RefreshStartupStateAsync(cancellationToken);
        Changed?.Invoke();
    }

    // 使用者可能已在 Windows 設定變更 StartupTask，進入設定頁時重新讀取。
    public async Task RefreshStartupStateAsync(CancellationToken cancellationToken = default) {
        startupState = IsStartupRegistrationAvailable
            ? await startup.GetStateAsync(cancellationToken)
            : StartupRegistrationState.NotRegistered;
        Changed?.Invoke();
    }

    public async Task SetCloseBehaviorAsync(CloseBehavior value, CancellationToken cancellationToken = default) {
        await SaveAsync(current => current with { CloseBehavior = value }, text => CloseBehaviorErrorText = text, cancellationToken);
    }

    public async Task SetStartMinimizedAsync(bool value, CancellationToken cancellationToken = default) {
        if (!await SaveAsync(current => current with { StartMinimized = value }, text => StartupErrorText = text, cancellationToken)) {
            return;
        }

        // 登錄機碼版的啟動參數寫在命令列內，已啟用開機自動啟動時一併更新；StartupTask 版不帶參數，由 InitialPresentation 讀取偏好。
        bool wasEnabled = startupState == StartupRegistrationState.Registered;
        startup = CreateStartupRegistration(value);
        if (wasEnabled && IsStartupRegistrationAvailable && !packageIdentity.HasIdentity) {
            StartupErrorText = await TryChangeStartupAsync(() => startup.EnableAsync(cancellationToken))
                ? null
                : "無法更新開機自動啟動的啟動參數。";
        }

        await RefreshStartupStateAsync(cancellationToken);
    }

    public async Task SetStartupEnabledAsync(bool enabled) {
        if (IsStartupRegistrationAvailable) {
            bool succeeded = await TryChangeStartupAsync(() => enabled ? startup.EnableAsync() : startup.DisableAsync());
            StartupErrorText = succeeded ? null : "無法變更開機自動啟動，請稍後再試。";
            await RefreshStartupStateAsync();
        }
    }

    private async Task<bool> SaveAsync(Func<AppSettings, AppSettings> apply, Action<string?> setErrorText, CancellationToken cancellationToken) {
        JsonSettingsSaveResult<AppSettings> result = await store.UpdateAsync(apply, cancellationToken);
        if ((result.Status is JsonSettingsSaveStatus.Saved or JsonSettingsSaveStatus.Unchanged) && result.Value is not null) {
            settings = result.Value;
            setErrorText(null);
            Changed?.Invoke();
            return true;
        }

        setErrorText("無法儲存設定，請稍後再試。");
        Changed?.Invoke();
        return false;
    }

    // 寫入或刪除失敗時兩種註冊實作都回傳 Unknown；命令列過長或以 dotnet.exe 啟動時登錄機碼版另以失敗的工作傳遞 InvalidOperationException。
    // 兩者都視同變更失敗，不讓例外落到頁面的錯誤邊界。
    private static async Task<bool> TryChangeStartupAsync(Func<Task<StartupRegistrationState>> change) {
        try {
            return await change() != StartupRegistrationState.Unknown;
        } catch (InvalidOperationException) {
            return false;
        }
    }

    private IStartupRegistration CreateStartupRegistration(bool startMinimized) {
        return StartupRegistrations.Create(
            packageIdentity,
            new StartupRegistrationOptions {
                ValueName = appId,
                Arguments = startMinimized ? [StartMinimizedArgument] : []
            }
        );
    }
}
