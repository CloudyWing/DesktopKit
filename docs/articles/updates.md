# 軟體更新

本篇說明以 Velopack 為基礎的更新功能，包含初始化、MSIX 版的更新方式、套用閘門（`IUpdateApplyGate`）與 Hook、偏好儲存、新版通知、關閉時套用與自訂更新來源。

## 初始化 Velopack

`VelopackApp` 必須在任何 UI 初始化之前執行。Velopack 預設會在啟動時自動套用已下載的更新並重新啟動；呼叫 `SetAutoApplyOnStartup(false)` 關閉後，更新只會在使用者按下「套用並重新啟動」時套用；若啟用「關閉時套用」（見「[關閉時套用](#關閉時套用)」），App 關閉時也會套用。

```csharp
public App() {
    VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
}
```

使用 `DesktopApp`（見「[啟動流程組裝](getting-started.md#啟動流程組裝)」）時不必自行呼叫 `VelopackApp`。入口在 `DesktopApp.Attach` 內依上述設定執行（以 MSIX 套件身分執行時略過），需要補充設定時使用 `DesktopAppOptions.Velopack.Configure`。上列寫法適用於不使用入口的 App。

App 使用 `StartupRegistration` 寫入開機自動啟動時（見「[開機自動啟動](system-services.md#開機自動啟動)」），將 `DesktopAppOptions.Velopack.StartupRegistrationValueName` 設為與 `StartupRegistrationOptions.ValueName` 相同的值名稱，入口即在 Velopack 解除安裝前呼叫 `StartupRegistration.TryDisableIfMatchesExecutable()`，只在登錄值指向目前執行檔時刪除，藉此嘗試清除指向已刪除程式的開機啟動值。登錄存取被拒絕，或值指向的路徑與目前執行檔不同時，值可能保留。

```csharp
options.Velopack.StartupRegistrationValueName = options.AppId;   // 與 StartupRegistrationOptions.ValueName 相同
```

- 預設為 `null`，不處理。值不可為空白，也不可含反斜線或控制字元，不合法時 `DesktopApp.Attach` 擲出 `ArgumentException`。
- 入口的解除安裝掛鉤先於 `Configure` 內掛上的解除安裝掛鉤執行。掛鉤內的失敗只寫入 `Trace`，不影響後續掛鉤與解除安裝。
- `Velopack.Replacement` 有值或 `Velopack.IsEnabled` 為 `false` 時不處理。以 `Replacement` 接手，或以 `StartupRegistrationOptions.ExecutablePath` 指向其他執行檔的 App，在自己的解除安裝掛鉤（`OnBeforeUninstallFastCallback`）呼叫 `StartupRegistration.TryDisableIfMatchesExecutable()`。
- MSIX 版不受影響，StartupTask 由 Windows 隨套件移除處理。
- 只清除執行解除安裝的使用者的值。

`vpk pack` 會靜態檢查主要執行檔的入口組件是否呼叫 `VelopackApp.Run()`。使用 `DesktopApp` 時呼叫位於 DesktopKit 的組件內，檢查找不到而中止打包，打包時加上 `--skipVeloAppCheck`。

## MSIX 版由 Microsoft Store 更新

以 MSIX 套件身分執行時（`IPackageIdentity.HasIdentity` 為 `true`），更新由 Microsoft Store 負責。`UpdateService` 的階段為 `UpdatePhase.ManagedByStore`，不啟動定時檢查、不呼叫更新來源，也不套用 Velopack 更新。`CheckAsync` 與 `DownloadAsync` 回傳目前狀態，關閉時套用也不執行。使用 `DesktopApp` 時，`IPackageIdentity` 由入口註冊；單獨使用 Updates 套件時，在容器註冊 `IPackageIdentity`（Wpf 套件提供 `WindowsPackageIdentity`），沒有註冊時視為沒有套件身分。

`UpdateSettingsPanel` 在這個階段只顯示目前版本與「由 Microsoft Store 更新」，不顯示「自動檢查更新」開關、更新模式與檢查按鈕。`StatusTextSelector` 可以替換這段狀態文字。

## 決定何時可以套用更新

`IUpdateApplyGate` 由 App 實作，有兩種寫法。

立即判斷，不可套用時給出原因：

```csharp
public sealed class ExportApplyGate : IUpdateApplyGate {
    private readonly ExportState exportState;

    public ExportApplyGate(ExportState exportState) {
        this.exportState = exportState;
        exportState.Changed += (_, _) => AvailabilityChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? AvailabilityChanged;

    public UpdateApplyAvailability GetAvailability() {
        return exportState.IsRunning
            ? new UpdateApplyAvailability { CanApply = false, Reason = "匯出進行中，請完成後再更新。" }
            : new UpdateApplyAvailability { CanApply = true };
    }

    public ValueTask<UpdateApplyGateResult> EnterAsync(CancellationToken cancellationToken) {
        UpdateApplyAvailability availability = GetAvailability();
        return ValueTask.FromResult(availability.CanApply
            ? UpdateApplyGateResult.Granted()
            : UpdateApplyGateResult.Denied(availability.Reason!));
    }
}
```

可等待，等進行中的作業結束後再放行：

```csharp
public async ValueTask<UpdateApplyGateResult> EnterAsync(CancellationToken cancellationToken) {
    // 等待時間超過 DesktopKitUpdateOptions.ApplyGateTimeout（預設 30 秒）時，cancellationToken 會被取消。
    IAsyncDisposable lease = await operationCoordinator.AcquireExclusiveAsync(cancellationToken);
    return UpdateApplyGateResult.Granted(lease);   // 套用流程結束後釋放租約
}
```

`GetAvailability()` 在可等待的形式下回傳 `CanApply = true`，按鈕保持可按。閘門拒絕時，面板停用「套用並重新啟動」並顯示 `Reason`。

以忙碌狀態協調器判定時，使用 `Updates` 提供的封裝閘門，不需要自己撰寫：

```csharp
services.AddDesktopKitBusyCoordinator();
services.AddDesktopKitBusyUpdateApplyGate(options => {
    options.BusyReason = "匯出進行中，請完成後再更新。";   // 選用，預設依 UI 語系，繁體中文為「作業進行中，請完成後再更新。」
});
services.AddDesktopKitUpdates("https://github.com/owner/repo");
```

- `AddDesktopKitBusyUpdateApplyGate` 與 `AddDesktopKitUpdates` 的呼叫順序不拘。App 已註冊自己的 `IUpdateApplyGate` 時不覆蓋。解析閘門需要已註冊 `IBusyCoordinator`，因此要先呼叫 `AddDesktopKitBusyCoordinator`。
- 封裝閘門的判定、套用與關閉時的行為見「[忙碌狀態協調](busy-and-operations.md#忙碌狀態協調)」。

## 套用前的準備作業

`IUpdateApplyHook` 在閘門放行後、套用前執行，可註冊多個並依註冊順序執行。回傳失敗結果時套用會中止，更新維持在下載完成、可立即套用的階段，面板顯示「v{版本} 已下載完成，可立即套用」與「已取消套用：{原因}」。

Hook 可能在執行緒集區的執行緒上執行（關閉時套用一律如此），實作不可依賴 UI 執行緒，內部的 `await` 建議加上 `ConfigureAwait(false)`。

```csharp
public sealed class SaveStateHook : IUpdateApplyHook {
    public async ValueTask<UpdateHookResult> BeforeApplyAsync(CancellationToken cancellationToken) {
        bool saved = await SaveDraftsAsync(cancellationToken).ConfigureAwait(false);
        return saved ? UpdateHookResult.Success : UpdateHookResult.Failure("尚有未儲存的資料。");
    }
}
```

## 儲存偏好

主題模式（`IThemePreferenceStore`）與更新偏好（`IUpdatePreferenceStore`，含自動檢查更新與下載模式）預設只保存在記憶體，重新啟動後回到預設值。App 實作介面即可寫入自己的設定檔。

```csharp
public sealed class MyThemePreferenceStore : IThemePreferenceStore {
    // 同步讀取，第一次繪製就能套用已儲存的主題，畫面不會先以預設主題閃一下。
    public ThemeMode Load() {
        return ReadModeFromSettings();
    }

    public Task SaveAsync(ThemeMode mode, CancellationToken cancellationToken) {
        return WriteModeToSettingsAsync(mode, cancellationToken);
    }
}
```

`IUpdatePreferenceStore` 以同樣的方式儲存「自動檢查更新」（預設為開啟）與更新的下載模式。下載模式為 `UpdateDownloadMode.Automatic`（新版自動在背景下載）或 `UpdateDownloadMode.Manual`（使用者按下「下載」才下載），`LoadDownloadMode()` 回傳 `null` 表示尚未儲存。尚未儲存時採用 `DesktopKitUpdateOptions.DefaultDownloadMode`，預設為 `Automatic`。

```csharp
services.AddDesktopKitUpdates("https://github.com/your-name/your-app", options => {
    options.DefaultDownloadMode = UpdateDownloadMode.Manual;   // 使用者尚未選擇時的下載模式
});
```

### 固定下載模式

App 只提供一種下載方式時，以 `DefaultDownloadMode` 指定模式，並隱藏面板的更新模式選項：

```razor
<UpdateSettingsPanel ShowDownloadMode="false" />
```

隱藏時，面板的預設說明文字也不提下載方式，以 `Description` 指定的文字照常顯示。`ShowDownloadMode` 只影響顯示。使用者先前儲存過下載模式時，生效的仍是儲存的值；這類 App 需要固定模式時，在啟動時呼叫 `SetDownloadModeAsync`，或讓 `LoadDownloadMode()` 回傳固定的值。

### 檔案型偏好儲存

套件也提供檔案型的實作，需要先呼叫 `AddDesktopKitStorage`（見「[註冊服務](getting-started.md#註冊服務)」）。`FileThemePreferenceStore` 把主題模式存成資料目錄內的 `theme.json`，內容形如 `{ "Mode": "Dark" }`。`FileUpdatePreferenceStore` 把「自動檢查更新」與下載模式存成 `updates.json`，內容形如 `{ "AutoCheckEnabled": true, "DownloadMode": "Manual" }`，尚未儲存下載模式時沒有 `DownloadMode` 欄位。兩者的第二個建構函式參數可改檔案的相對路徑。

```csharp
services.AddDesktopKitStorage("MyApp");
services.AddSingleton<IThemePreferenceStore, FileThemePreferenceStore>();
services.AddSingleton<IUpdatePreferenceStore, FileUpdatePreferenceStore>();
```

檔案不存在時使用預設值（主題為「跟隨系統」，自動檢查為開啟，下載模式為 `DefaultDownloadMode`），寫入一筆 Information 記錄。檔案內容損毀或主題模式不是已定義的值時同樣使用預設值，寫入一筆 Warning 記錄。`FileThemePreferenceStore` 每次讀取都重新讀檔並記錄；`FileUpdatePreferenceStore` 讀取時只讀檔一次，自動檢查與下載模式共用這次結果，只記錄一次；儲存時會重新讀檔，內容有問題時再記錄一次。檔案不會被改名、刪除或重寫，下一次儲存才會覆寫。`updates.json` 的下載模式無法辨識（未知的名稱、型別不符或未定義的數值）時，只有下載模式改用 `DefaultDownloadMode`，自動檢查更新的設定保留，同樣寫入一筆 Warning 記錄。已有自己的偏好格式的 App 可繼續註冊自己的實作。

主題選擇可直接使用 `ThemeModeSelector`（見「[元件說明](shell-and-components.md#元件說明)」）；需要自製選單時，選擇後呼叫 `ThemeService.SetModeAsync(ThemeMode.Dark)`。儲存失敗時主題仍套用於目前執行階段，`ThemeService.SaveErrorMessage` 提供可顯示的訊息，文字依目前 UI 語系。

## 新版就緒通知

`IUpdateService.UpdateReady` 事件在新版下載完成，或檢查到先前已下載、等待重新啟動套用的版本時觸發，同一處理序內同一版本只觸發一次。App 可訂閱它送出系統匣通知。

下載模式為 `Automatic` 時，檢查到新版就自動下載，下載完成後觸發。下載模式為 `Manual` 時，檢查到新版會停在可下載的階段，使用者呼叫 `DownloadAsync()`（設定面板的「下載」）並下載完成後才觸發；該版本先前已下載、等待重新啟動套用時，檢查後直接進入就緒並觸發。下載進行中可呼叫 `CancelDownload()` 取消，取消後回到可下載的階段，可再次呼叫 `DownloadAsync()`。`CancelDownload()` 回傳 `true` 只代表已送出取消要求，下載恰好在取消生效前完成時，狀態以完成為準，最終結果以 `State` 或 `StateChanged` 判斷。可下載的階段可呼叫 `DismissAvailableUpdate()` 放棄本次更新通知，回傳 `true` 表示已略過；不在可下載的階段，或檢查、下載進行中而沒有略過時回傳 `false`。

## 關閉時套用

啟用 `ApplyUpdateOnExit` 後，在 App 關閉流程的最後一步呼叫 `ApplyOnExitAsync`，已下載的更新會在 App 結束後套用。Velopack 的更新程式只會等待 60 秒，App 需在這段時間內結束。

```csharp
protected override void OnExit(ExitEventArgs e) {
    IUpdateService? updateService = serviceProvider?.GetService<IUpdateService>();
    serviceProvider?.Dispose();

    updateService?.ApplyOnExitAsync().GetAwaiter().GetResult();
    base.OnExit(e);
}
```

`ApplyOnExitAsync` 在釋放服務容器之後呼叫，閘門與 Hook 的實作不可依賴已釋放的服務。方法在執行緒集區上執行閘門判斷與 Hook，因此可以像上面的範例一樣在 `OnExit` 同步等待。關閉時套用只以閘門的立即判斷決定可否套用，不等待進行中的作業結束；判斷為不可套用或任一 Hook 失敗時不套用，更新留待下次。

使用 `DesktopApp` 時，入口以關閉流程的最後一步呼叫 `ApplyOnExitAsync`，順序在釋放服務容器與單一執行個體之後，App 不必自行覆寫 `OnExit`。`DesktopAppOptions.ApplyUpdateOnExit` 預設為 `true`，設為 `false` 時入口不呼叫。是否真的套用仍由 `AddDesktopKitUpdates` 的 `ApplyUpdateOnExit` 選項決定，服務未註冊時略過。

## 自訂更新來源

預設使用 `GithubSource`。需要自訂 feed 時註冊 `IUpdateFeedProvider`，回傳網址。網址必須是不含帳號密碼的絕對 HTTPS 網址，不合規時更新狀態顯示失敗原因，不會退回 GitHub。

套用更新時若無法取得自訂更新來源，設定面板會顯示「已取消套用：無法取得自訂更新來源，請稍後再試。」，已下載的更新仍可在稍後再次套用。
