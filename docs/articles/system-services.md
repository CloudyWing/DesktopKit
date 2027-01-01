# 系統服務

本篇說明檔案對話框、剪貼簿與外部啟動等原生服務，以及開機自動啟動、啟動時最小化、工作目錄修正、視窗位置記憶、作業期間防止睡眠、Store 授權與可復原檔案操作。

## 原生服務介面

`Core` 定義檔案對話框、剪貼簿文字與外部啟動（`IExternalLauncher` 與 `IFileLauncher`，見「[外部啟動](#外部啟動)」）的介面，介面與選項型別不含 WPF、WinForms、`System.Drawing` 或 Win32 的型別。`CloudyWing.DesktopKit.Wpf` 提供三者的實作 `WpfFileDialogService`（含多選介面 `IMultiFileDialogService`）、`WpfClipboardService` 與 `ShellExternalLauncher`（含 `IFileLauncher`），以 `AddDesktopKitWpfSystemServices` 註冊：

```csharp
services.AddDesktopKitWpfSystemServices();
```

`AddDesktopKitWpfSystemServices` 以 TryAdd 註冊九個服務（`IPackageIdentity`、`IFileDialogService`、`IMultiFileDialogService`、`IClipboardService`、`IExternalLauncher`、`IFileLauncher`、`IStoreLicenseService`、`IStoreQueryService` 與 `IRecycleBin`），App 先註冊者優先；註冊時不做任何 I/O，`Application` 在實際使用服務時才需要存在。不註冊 `IUserNotificationService`，見「[通知](prompts-and-errors.md#通知)」。

這個方法沒有設定選項的參數。需要調整 `ExternalLauncherOptions` 或 `WpfClipboardOptions` 時，在呼叫它之前先以 `AddSingleton` 註冊選項的執行個體，`ShellExternalLauncher` 與 `WpfClipboardService` 的建構函式直接接收這兩個具體型別，由容器注入：

```csharp
services.AddSingleton(new ExternalLauncherOptions { AllowedUrlSchemes = ["https"] });
services.AddSingleton(new WpfClipboardOptions { MaxAttempts = 3 });
services.AddDesktopKitWpfSystemServices();
```

`services.Configure<ExternalLauncherOptions>(...)` 這類 `IOptions<T>` 的設定不會被這兩個服務讀取，設定不會生效。

```csharp
public interface IFileDialogService {
    Task<string?> PickFileAsync(FilePickerOptions options, CancellationToken cancellationToken = default);
    Task<string?> PickFolderAsync(FolderPickerOptions options, CancellationToken cancellationToken = default);
    Task<string?> PickSaveFileAsync(SaveFilePickerOptions options, CancellationToken cancellationToken = default);
}

public interface IMultiFileDialogService {
    Task<IReadOnlyList<string>> PickFilesAsync(FilePickerOptions options, CancellationToken cancellationToken = default);
}

public interface IClipboardService {
    Task<bool> TrySetTextAsync(string text, CancellationToken cancellationToken = default);
    Task<string?> TryGetTextAsync(CancellationToken cancellationToken = default);
}
```

```csharp
// fileDialogs 為從 DI 取得的 IFileDialogService
string? path = await fileDialogs.PickSaveFileAsync(
    new SaveFilePickerOptions {
        Title = "匯出設定",
        Filters = [new FileTypeFilter { Description = "JSON 檔案", Extensions = [".json"] }],
        SuggestedFileName = "settings.json",
        DefaultExtension = ".json"
    },
    cancellationToken
);

if (path is null) {
    return;   // 使用者取消
}
```

- 回傳值是所選項目的完整路徑，使用者取消時回傳 `null`，不擲出例外。
- 一次選取多個檔案使用 `IMultiFileDialogService.PickFilesAsync`。回傳完整路徑清單，順序由系統對話框決定；使用者取消或應用程式已在關閉時回傳空清單。執行緒、owner、篩選驗證與權杖的行為同 `PickFileAsync`。
- 所有方法可由任何執行緒呼叫，實作負責切到 UI 執行緒。權杖在對話框顯示前已取消時，回傳的工作以取消結束，`await` 時擲出 `OperationCanceledException`，顯示之後取消權杖不會中斷對話框。
- `FileTypeFilter` 的副檔名含前置點，空清單代表所有檔案。`InitialDirectory` 不存在時由實作忽略，`Title` 與 `SuggestedFileName` 未設定時使用系統預設。
- 開啟檔案與另存新檔都可用 `SuggestedFileName` 預先填入檔名。只填檔名，資料夾由 `InitialDirectory` 指定。欄位已有完整路徑時，以 `Path.GetDirectoryName` 與 `Path.GetFileName` 拆開後分別傳入。
- `TrySetTextAsync` 成功回傳 `true`，剪貼簿被其他程式占用等失敗時回傳 `false`；`TryGetTextAsync` 在沒有文字或無法讀取時回傳 `null`。剪貼簿失敗不擲出例外；`text` 為 `null` 時擲出 `ArgumentNullException`，權杖取消時擲出 `OperationCanceledException`，`Application` 尚未建立時擲出 `InvalidOperationException`。
- 另存新檔選到已存在的檔案時，系統對話框預設詢問是否取代。`SaveFilePickerOptions.IsOverwritePromptEnabled` 設為 `false` 時不詢問，回傳的路徑可能指向既有檔案，由 App 決定覆寫、改用其他檔名或取消儲存。

`WpfFileDialogService` 與 `WpfClipboardService` 的行為如下。

- 對話框以主視窗為 owner。主視窗尚未建立、尚未顯示、隱藏到系統匣或處於啟動時最小化的隱藏狀態時不指定 owner，使對話框能出現在最上層；最小化的視窗仍算可見，會被當 owner。
- 呼叫端不必在 UI 執行緒，對話框切到 UI 執行緒顯示，呼叫端不會被模態對話框阻塞。應用程式已在關閉時不顯示對話框，視同使用者取消。
- 篩選的說明為空白或含 `|`、控制字元，或副檔名不是 `.` 加一個以上字元（含 `* ? ; | \ / : "` `<` `>` 與空白、控制字元），以及 `DefaultExtension` 不合法時，在呼叫端執行緒擲出 `ArgumentException`。多個篩選依序顯示，不會自動附加「所有檔案」項目。
- 剪貼簿被其他程式占用時自動重試，最多 5 次嘗試，兩次之間固定等待 100 毫秒（最壞額外等待約 400 毫秒），次數與間隔可由 `WpfClipboardOptions` 的 `MaxAttempts` 與 `RetryDelay` 調整。`MaxAttempts` 至少為 1，`RetryDelay` 不可為負且不超過約 49.7 天，不合法時建構服務會擲出 `ArgumentOutOfRangeException`。重試期間 UI 執行緒不被阻塞。只重試剪貼簿暫時被占用的錯誤，其他失敗記錄後直接回傳 `false` 或 `null`，重試用盡也回傳 `false` 或 `null`，不擲出例外。權杖在嘗試之前或等待期間被取消時擲出 `OperationCanceledException`。

## 外部啟動

`Core` 的 `IExternalLauncher` 以系統預設程式開啟網址與資料夾，`ShellExternalLauncher` 是 `Wpf` 的實作，由 `AddDesktopKitWpfSystemServices` 註冊（見「[原生服務介面](#原生服務介面)」）。驗證不通過與啟動失敗以 `ExternalLaunchStatus` 回報，不擲出例外，因為網址與路徑常來自不受信任的來源；參數為 `null` 與權杖取消的例外見下方。

```csharp
// launcher 為從 DI 取得的 IExternalLauncher
ExternalLaunchStatus status = await launcher.OpenUrlAsync("https://example.com/help");
ExternalLaunchStatus folder = await launcher.OpenFolderAsync(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Exports"));
```

| 狀態 | 意義 |
| --- | --- |
| `Started` | 已交給系統開啟 |
| `Rejected` | 目標不符合規則，包含網址不合法、協定不被允許、含帳號密碼，或路徑不是完整路徑、含無效的路徑字元 |
| `NotFound` | 資料夾不存在，或路徑指向檔案 |
| `Failed` | 啟動程序擲出例外，例如沒有預設瀏覽器或被原則封鎖 |

- 網址預設只允許 `http` 與 `https`，拒絕含帳號密碼的網址（例如 `https://user:pass@host`）。啟動時使用驗證後的網址，不使用原始字串。
- `ExternalLauncherOptions.AllowedUrlSchemes` 只能是 `http` 與 `https` 的非空子集（不分大小寫），App 要限縮為只允許 `https` 時設為 `["https"]`。其他協定不開放，交給系統開啟任意協定有啟動任意程式的風險。空集合或含其他值時，建構 `ShellExternalLauncher` 擲出 `ArgumentException`。
- 資料夾必須是完整路徑，且必須先確認是存在的目錄才交給系統，因為系統對檔案路徑會執行該檔案。相對路徑一律 `Rejected`。
- 驗證與啟動在執行緒集區執行，網路路徑不會阻塞呼叫端。作業系統沿用既有處理序（例如已開啟的檔案總管）而不建立新處理序時，也視為 `Started`。
- `url` 或 `path` 為 `null` 擲出 `ArgumentNullException`，權杖在啟動前已取消時，回傳的工作以取消結束，`await` 時擲出 `OperationCanceledException`。記錄只寫原因類別、例外類型與錯誤碼，不寫網址與路徑。

### 開啟檔案與在檔案總管中選取

`Core` 的 `IFileLauncher` 以系統預設程式開啟檔案，或在檔案總管開啟所在資料夾並選取項目，由 `ShellExternalLauncher` 實作。可開啟的副檔名由 App 指定，預設為空，任何檔案都不開啟：

```csharp
services.AddSingleton(new ExternalLauncherOptions { AllowedFileExtensions = [".txt", ".xlsx"] });
services.AddDesktopKitWpfSystemServices();

// fileLauncher 為從 DI 取得的 IFileLauncher
ExternalLaunchStatus opened = await fileLauncher.OpenFileAsync(path);
ExternalLaunchStatus shown = await fileLauncher.ShowInFolderAsync(path);
```

| 狀態 | `OpenFileAsync` | `ShowInFolderAsync` |
| --- | --- | --- |
| `Started` | 已交給系統開啟，不保證開啟成功 | 已要求檔案總管選取 |
| `Rejected` | 路徑不合規則或副檔名不在允許清單 | 路徑不合規則 |
| `NotFound` | 副檔名在允許清單內，但檔案不存在或路徑指向資料夾 | 檔案與資料夾都不存在 |
| `Failed` | 啟動程序擲出例外，例如沒有關聯的程式 | 檔案總管回報失敗 |

- `OpenFileAsync` 先檢查副檔名，再檢查檔案是否存在。副檔名不在允許清單時一律 `Rejected`，與檔案是否存在無關。
- 路徑必須是完整路徑。裝置路徑（`\\?\`、`\\.\`、`\??\`）與替代資料流語法（磁碟機代號之後的冒號）一律 `Rejected`。
- `AllowedFileExtensions` 每一項含前置點，比對不分大小寫。格式不合，或含可執行與腳本類副檔名（`.exe .com .scr .pif .cpl .msi .msp .msix .msixbundle .appx .appxbundle .appinstaller .application .appref-ms .settingcontent-ms .bat .cmd .ps1 .psm1 .psd1 .vbs .vbe .js .jse .wsf .wsh .hta .jar .reg .lnk .url .scf .inf .dll .msc .chm`）時，建構 `ShellExternalLauncher` 擲出 `ArgumentException`。
- 上列清單只涵蓋已知類型。放進允許清單的其他副檔名由系統的關聯程式開啟，可能帶有巨集等可執行內容，App 要依自己的來源決定清單。
- `ShowInFolderAsync` 不套用副檔名清單，也不執行項目。
- 開啟檔案不附加任何命令列引數。`path` 為 `null` 擲出 `ArgumentNullException`；記錄只寫原因類別、例外類型與錯誤碼，不寫路徑。

## 開機自動啟動、啟動時最小化與工作目錄

### 開機自動啟動

非 MSIX 版的開機自動啟動由 `StartupRegistration` 在目前使用者的 `Run` 登錄機碼（`HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`）註冊、移除與查詢啟動項目，不需要系統管理員權限。

```csharp
IStartupRegistration startup = StartupRegistrations.Create(
    WindowsPackageIdentity.Current,
    new StartupRegistrationOptions {
        ValueName = "MyApp",                    // 必填，非 MSIX 版的登錄值名稱
        Arguments = ["--start-minimized"],      // 選用，非 MSIX 版才會寫入命令列
        StartupTaskId = "AppStartup"            // 選用，MSIX 版的 StartupTask 識別碼，預設為 AppStartup
    }
);

StartupRegistrationState enabled = await startup.EnableAsync();     // 寫入或覆寫，回傳操作之後的狀態
StartupRegistrationState state = await startup.GetStateAsync();
StartupRegistrationState disabled = await startup.DisableAsync();   // 回傳操作之後的狀態
```

- 非 MSIX 版的命令列為 `"<完整路徑>"` 加參數，路徑一律加雙引號，含空白、Tab 或雙引號的參數依 `CommandLineToArgvW` 的規則加引號與跳脫。`ExecutablePath` 為 `null` 時使用目前處理序的執行檔路徑。
- `GetStateAsync()` 回傳 `NotRegistered`、`Registered`、`RegisteredWithDifferentCommand` 或 `Unknown`。命令列與目前選項相同（不分大小寫）為 `Registered`；值存在但命令列不同（例如安裝路徑已改變），或目前選項無法組成命令列時，為 `RegisteredWithDifferentCommand`，呼叫 `EnableAsync()` 即可修正；值不是字串或讀取被拒絕為 `Unknown`。
- 非 MSIX 版的登錄值命令列不得超過 260 字元，超過時 `EnableAsync()` 擲出 `InvalidOperationException`，不寫入。執行檔路徑為 `null`、空白、不是完整路徑，或是 `dotnet.exe`（以 dotnet 主機執行時註冊會啟動錯誤的程式）時同樣擲出，可由 `ExecutablePath` 指定正確的執行檔。
- 登錄寫入或刪除被拒絕（群組原則或防毒軟體）時寫入記錄，不擲出例外，`EnableAsync()` 與 `DisableAsync()` 在寫入或刪除失敗時回傳 `Unknown`，成功時回傳操作之後的狀態。
- `Registered` 只代表 `Run` 機碼有該值。使用者在工作管理員停用啟動項目時，Windows 另存停用狀態，值仍在 `Run` 機碼，非 MSIX 版不讀取該狀態，`GetStateAsync()` 仍回傳 `Registered`。Windows 也不保證 `Run` 項目的執行時間。
- `StartupRegistration.TryDisableIfMatchesExecutable()` 供解除安裝時清除自己寫入的值：只在 `Run` 值命令列的執行檔路徑與本執行個體的執行檔（`ExecutablePath`，未指定時為目前處理序的執行檔）相同時刪除。路徑不分大小寫比對，不比對參數，因此帶或不帶 `--start-minimized` 的值都視為本程式。值不存在、值不是字串、指向其他執行檔、無法取得本執行檔路徑，或本執行檔為 `dotnet.exe`（多個應用程式可能共用同一個 dotnet 主機，無法辨識值屬於哪個應用程式）時不刪除並回傳 `true`；登錄讀取或刪除被拒絕時回傳 `false`，不擲出例外。`TryDisable()` 則不論值的內容一律刪除。
- Velopack 版由入口在解除安裝前呼叫 `TryDisableIfMatchesExecutable()`，設定方式見「[初始化 Velopack](updates.md#初始化-velopack)」。只清除執行解除安裝的使用者的值，以其他使用者或提權身分解除安裝時，原使用者的值不會被清除。
- 開機自動啟動寫入登錄，不受 `DESKTOPKIT_USER_DATA_DIRECTORY` 導向影響（見「[原子設定儲存與資料目錄](storage-and-security.md#原子設定儲存與資料目錄)」）。UI 測試導向資料目錄時不應切換這項設定，否則會改動測試機器的真實登錄；專案範本的處理見「[專案範本](getting-started.md#專案範本)」。

以 MSIX 套件身分執行時，開機自動啟動改用套件 manifest 宣告的 StartupTask，不寫入 `Run` 登錄機碼。`StartupRegistrations.Create` 依 `IPackageIdentity.HasIdentity` 選擇實作，兩種實作都是 `IStartupRegistration`，以 `GetStateAsync` 查詢狀態，`EnableAsync` 與 `DisableAsync` 回傳操作之後的狀態。`StartupRegistrationOptions.StartupTaskId`（預設 `AppStartup`）須與 manifest 宣告的 StartupTask 識別碼相同。

- 狀態除上述四種外，StartupTask 另有 `DisabledByUser`（使用者在 Windows 設定停用）、`DisabledByPolicy`（系統管理原則停用）與 `EnabledByPolicy`（系統管理原則啟用）。這三種狀態下 `EnableAsync` 與 `DisableAsync` 不變更設定，原樣回傳狀態；使用者停用後須由使用者到 Windows 設定的「啟動應用程式」重新開啟。manifest 沒有宣告該識別碼或呼叫 WinRT 失敗時回傳 `Unknown` 並寫入警告記錄。
- StartupTask 不能帶命令列參數，因此 `--start-minimized` 不適用。`DesktopApp.IsStartupTaskActivation` 指出本次是否由 StartupTask 啟動，`StartMinimizedOptions.StartMinimizedOnStartupTask` 為 `true` 時，開機啟動會以最小化顯示。App 在 `InitialPresentation.Configure` 依自己保存的偏好設定這個值。

設定頁使用 `StartupSettingsSection` 顯示開關與「啟動時最小化」選項，區塊只負責畫面，註冊與保存由 App 呼叫 `IStartupRegistration` 完成。`GetStateAsync()` 的結果對應到區塊參數如下：

| `StartupRegistrationState` | 區塊參數 |
| --- | --- |
| `Registered` | `Enabled` 為 `true` |
| `NotRegistered` | `Enabled` 為 `false` |
| `RegisteredWithDifferentCommand` | `Enabled` 為 `false`，並以 `WarningText` 說明登錄值與目前的執行檔不同，使用者開啟開關即可修正 |
| `Unknown` | `Disabled` 為 `true`，並以 `DisabledReason` 說明無法讀取狀態 |
| `DisabledByUser` | `Enabled` 為 `false`，`DisabledBy` 為 `StartupDisabledBy.User`，區塊停用開關並顯示內建說明：已被使用者停用，須到 Windows 設定的「啟動應用程式」重新開啟 |
| `DisabledByPolicy` | `Enabled` 為 `false`，`DisabledBy` 為 `StartupDisabledBy.Policy`，區塊停用開關並顯示內建說明：已由系統管理原則控制，無法在此變更 |
| `EnabledByPolicy` | `Enabled` 為 `true`，`DisabledBy` 為 `StartupDisabledBy.Policy`，說明同上 |

`DisabledBy` 的說明文字由區塊依顯示當下的 UI 語系取用，App 不需要自行撰寫與切換語系。需要不同的措辭時傳入 `DisabledReason`，它不為空白時優先於內建說明，文字與語系由 App 負責。

```razor
<StartupSettingsSection Enabled="@enabled" EnabledChanged="@OnEnabledChanged"
                        StartMinimized="@startMinimized" StartMinimizedChanged="@OnStartMinimizedChanged"
                        Disabled="@(disabledReason is not null)" DisabledReason="@disabledReason"
                        DisabledBy="@disabledBy"
                        WarningText="@warningText" Saving="@saving" ErrorText="@errorText" />
```

`EnabledChanged` 的處理常式呼叫 `EnableAsync()` 或 `DisableAsync()`，兩種實作在寫入失敗時都回傳 `Unknown`，Run 登錄機碼版無法組成命令列時另以失敗的工作傳遞 `InvalidOperationException`；專案範本以這兩者判定失敗，失敗時由 App 設定 `ErrorText`。`ShowStartMinimized` 為 `false` 時不顯示「啟動時最小化」選項。「啟動時最小化」在開機自動啟動關閉時停用，並顯示啟用開關後才能設定的提示。

### 啟動時最小化

`StartMinimized.IsRequested` 判定命令列參數是否含 `--start-minimized`，`StartMinimized.Present` 依結果顯示視窗，取代原本的 `window.Show()`。

```csharp
bool startMinimized = StartMinimized.IsRequested(e.Args);   // 名稱可由 StartMinimizedOptions.Argument 覆寫

// 在視窗所屬的 UI 執行緒、第一次顯示之前呼叫，建議在啟動委派內、主視窗建立之後
StartupPresentation shown = StartMinimized.Present(
    mainWindow,
    startMinimized,
    new StartMinimizedPresentOptions { Tray = tray, Logger = logger }   // 選用，兩者皆可省略
);
```

| 條件 | 動作 | 回傳 |
| --- | --- | --- |
| `startMinimized` 為 `false` | 一般顯示視窗 | `Shown` |
| 為 `true`，`Tray` 非 `null` 且圖示顯示成功 | 視窗保持隱藏 | `HiddenToTray` |
| 為 `true`，沒有指定 `Tray` | 以最小化顯示在工作列 | `Minimized` |
| 為 `true`，圖示無法顯示 | 以最小化顯示在工作列並寫入記錄 | `Minimized` |

- 參數名稱區分大小寫，只認一個名稱。`arguments` 為 `null` 擲出 `ArgumentNullException`，`Argument` 為空白擲出 `ArgumentException`。
- 隱藏只在系統匣圖示確定顯示成功時才發生，否則一律以最小化顯示，使用者不會遇到沒有任何入口的視窗。隱藏路徑的圖示由 `Present` 顯示，不受 App 自己的圖示可見性規則約束。使用者從系統匣「開啟」時，App 的 `tray.OpenRequested` 處理常式以 `WindowActivation.Restore` 還原視窗。
- 最小化顯示時不啟用視窗（`ShowActivated` 為 `false`），避免開機自動啟動時搶走使用者目前的前景。
- 使用 `BlazorWebViewHost` 時，視窗第一次顯示就是最小化，或呼叫 `Start()` 時視窗已顯示且處於最小化，WebView 延後到視窗第一次離開最小化才加入視窗（WebView2 無法在最小化的視窗中初始化繪圖），還原之前 Blazor 不會執行。此期間的重建要求會被捨棄。
- 第二個執行個體帶同一個參數時，既有的執行個體以 `StartMinimized.IsRequested` 判定是否還原視窗，見「[單一執行個體](wpf-host.md#單一執行個體)」。
- 使用 `DesktopApp` 時，入口在視窗初次顯示時依命令列參數判定是否最小化（`StartMinimized.IsRequested`）；由開機啟動（`IsStartupTaskActivation`）且 `StartMinimizedOnStartupTask` 為 `true` 時也最小化。入口再呼叫 `StartMinimized.Present`，系統匣取自 `MainWindow.Tray`。參數名稱寫在 `DesktopAppOptions.InitialPresentation.Configure`，`IsEnabled = false` 時一般顯示視窗，`Replacement` 可取代整段。單一執行個體的啟用要求也依同一個 `Configure` 設定的參數名稱判定是否還原視窗，`IsEnabled = false` 或使用 `Replacement` 時同樣適用。
- 因繪圖執行緒失效而換新程序時，主視窗隱藏或最小化的話，新程序的命令列帶有同一個參數名稱，因此新程序同樣以最小化啟動；主視窗可見時不帶，見「[繪圖執行緒失效後換新程序](wpf-host.md#繪圖執行緒失效後換新程序)」。

### 工作目錄修正

`WorkingDirectoryGuard.Apply` 在工作目錄位於安裝目錄內時，改到使用者目錄，避免行程鎖住安裝目錄而使更新或解除安裝失敗。預設關閉。

```csharp
WorkingDirectoryGuard.Apply(new WorkingDirectoryOptions {
    IsEnabled = true,
    // ApplicationDirectory = @"C:\Users\<使用者>\AppData\Local\MyApp",   // 預設為 AppContext.BaseDirectory
    // FallbackDirectory = null                                    // 預設為使用者設定檔目錄
});
```

- `IsEnabled` 預設為 `false`，此時 `Apply` 不讀取任何目錄、不做任何事，回傳 `false`。目前工作目錄等於或位於安裝目錄內（不分大小寫，`app2` 不算 `app` 的子目錄）且替代目錄存在時才變更，回傳 `true`。
- 判定或設定失敗時維持原工作目錄，只寫入記錄，不中斷啟動。
- 呼叫順序為先把相對路徑的啟動參數轉成絕對路徑，再呼叫 `Apply`，最後建立 `SingleInstanceCoordinator`。否則變更工作目錄會改變相對路徑的解析結果，後續行程與管道也不會在新的工作目錄下運作。
- 變更只影響之後以預設工作目錄啟動的子處理序與相對路徑解析，已開啟的檔案控制代碼不受影響。
- 安裝後的程式所在目錄與安裝根目錄的關係依安裝方式而定，`ApplicationDirectory` 可覆寫為 App 實際的安裝根目錄。
- 使用 `DesktopApp` 時，入口在 WebView2 Runtime 檢查之後、單一執行個體協商之前呼叫 `Apply`。選項寫在 `DesktopAppOptions.WorkingDirectory`，仍預設關閉，`Configure` 內把 `IsEnabled` 設為 `true` 才修正。

## 視窗位置與大小記憶

`WindowPlacementTracker` 記住視窗的位置、大小與最大化狀態，下次啟動時還原。

```csharp
// 在視窗建立之後、第一次顯示（或 StartMinimized.Present）之前呼叫並等待
WindowPlacementTracker placement = await WindowPlacementTracker.AttachAsync(
    mainWindow,
    serviceProvider.GetRequiredService<AtomicFileStore>(),
    new WindowPlacementOptions { FileName = "window.json" }
);

// App 結束時釋放
placement.Dispose();
```

- 必須在視窗所屬的 UI 執行緒呼叫，否則擲出 `InvalidOperationException`。載入失敗（檔案損毀、版本較新、I/O 失敗）不擲出，使用預設位置。
- 位置檔預設為 `window.json`，位於 `AtomicFileStore` 的根目錄，檔名可由 `FileName` 覆寫（相對路徑，不可為空白或絕對路徑）。內容含 `schemaVersion`，變更之後延遲 `SaveDelay`（預設 1 秒，不可為負且不超過約 49.7 天）儲存，連續變更只儲存最後一次，關閉視窗與 `Dispose` 時有未儲存的變更會同步儲存一次，最多等待 2 秒。
- 座標全程使用實體像素的螢幕座標，不經過 WPF 裝置獨立單位的換算。儲存的 DPI 與目前螢幕的 DPI 不同時，尺寸依比例縮放，位置不變。`ResizeMode` 為 `NoResize` 或 `CanMinimize` 的視窗只還原位置。
- 記憶的位置與所有螢幕都不相交，或標題列可被滑鼠抓取的範圍不足（螢幕拔除、解析度或縮放改變）時，視窗回到 App 宣告的預設位置。座標或尺寸超出合理範圍也視為沒有可用的位置。記憶為最大化時，仍以最大化顯示。
- 套用位置時 `WindowStartupLocation` 會被設為 `Manual`，否則 `CenterScreen` 等設定會覆蓋還原的位置。記憶位置失效時不更改。
- 最小化狀態不儲存，最小化時保留進入最小化之前的最大化旗標與一般位置。記憶為最大化而以最小化啟動時，視窗第一次還原會回到最大化。視窗第一次顯示就是最小化時，記憶的位置與大小延後到第一次還原才套用，期間不會覆寫位置檔。沒有記憶的位置或記憶的位置無法套用時，第一次還原會把視窗置中於所在螢幕的工作區，之後當作一般位置儲存；App 以 `WindowStartupLocation.Manual` 指定明確的 `Left` 與 `Top` 時不置中。
- 位置檔損毀時使用預設位置，之後第一次儲存覆寫損毀的檔案。位置檔版本較新或無法遷移時，本次執行不儲存，不覆寫。
- 只涵蓋單一視窗。多視窗的 App 以不同的 `FileName` 各建立一個追蹤器。
- 使用 `DesktopApp` 時，入口在主視窗建立之後、初次顯示之前，以容器的 `AtomicFileStore` 為主視窗呼叫 `AttachAsync`，關閉時釋放。選項寫在 `DesktopAppOptions.WindowPlacement`，`IsEnabled = false` 時不還原也不記憶。

## 作業期間防止睡眠

`SleepPreventionGuard` 在指定鍵的作業進行期間阻止系統因閒置逾時而進入睡眠，依 `IOperationKeyMonitor`（見「[作業鍵觀察](busy-and-operations.md#作業鍵觀察)」）自動開始與結束。

```csharp
SleepPreventionGuard sleepGuard = new(
    serviceProvider.GetRequiredService<IOperationKeyMonitor>(),
    new SleepPreventionOptions {
        Keys = ["export", "backup"],   // 必填，非空，區分大小寫
        KeepDisplayOn = false          // 預設 false，只阻止系統睡眠
    },
    loggerFactory.CreateLogger<SleepPreventionGuard>()
);

// 需要被保護的作業必須給鍵
await using IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "export" }, cancellationToken);

// App 結束時釋放
sleepGuard.Dispose();
```

- 任一指定鍵有作業進行中即阻止睡眠，所有指定鍵的作業結束後解除。`IsPreventingSleep` 回報目前期望的狀態。
- 沒有鍵的作業（`BusyOperationOptions.Key` 為 `null`）無法被指定。
- 只阻止閒置逾時造成的系統睡眠，不阻止使用者主動讓電腦睡眠（按電源鈕、闔上蓋子），也不阻止螢幕保護程式。`KeepDisplayOn` 為 `true` 時另外保持螢幕開啟。
- `Keys` 為空或含空白時，建構擲出 `ArgumentException`；選項在建構時複製，之後的修改不影響。
- 不由服務註冊自動建立，因為需要 App 指定鍵。App 必須在結束時呼叫 `Dispose`，它會取消事件訂閱並解除睡眠需求。Modern Standby 裝置以電池供電時，作業系統可能依電源原則提前結束睡眠需求，因此不保證作業期間一定不會睡眠。長時間持有睡眠需求會加快耗電，作業結束後應立即結束租約。

## Store 授權

`IStoreLicenseService` 查詢 Microsoft Store 的 App 授權與 Add-on 授權，並發起 Add-on 購買。`IStoreQueryService` 查詢授權與商品資訊。Wpf 套件的 `WindowsStoreLicenseService` 由 `AddDesktopKitWpfSystemServices` 註冊，只在 MSIX 套件身分下可用。查詢授權不需要主視窗，要求購買則需要主視窗。

> 授權查詢、商品查詢與 Add-on 購買尚未用真實 Store 驗證。上架前請以 Store 的測試商品確認實際結果。

```csharp
StoreAppLicenseResult license = await storeLicense.GetAppLicenseAsync(cancellationToken);
if (license.Status == StoreServiceStatus.Available) {
    bool isTrial = license.IsTrial;
    bool hasPro = license.AddOnLicenses.Any(addOn => addOn.SkuStoreId == "9XXXXXXXXXXX" && addOn.IsActive);
}

StorePurchaseResult purchase = await storeLicense.RequestPurchaseAsync("9XXXXXXXXXXX", cancellationToken);
```

- `GetAppLicenseAsync` 的 `Status` 為 `Available` 時才有授權資料，`Unavailable` 表示沒有套件身分，`Failed` 表示呼叫 Store 失敗（例如逾時）。離線時由 Windows 回傳裝置上快取的授權。尚未購買不是失敗，`Status` 為 `Available`、`IsActive` 為 `false`。`AddOnLicenses` 依 SKU Store ID 排序，`ExpirationDate` 為 `null` 代表永久授權。
- `RequestPurchaseAsync` 的 `storeId` 是 Add-on SKU 的 Store ID，會開啟 Store 的購買對話框。結果為 `Succeeded`、`AlreadyPurchased`、`NotPurchased`（使用者取消或未完成）、`NetworkError`、`ServerError`、`Unavailable`（沒有套件身分）或 `Failed`。
- 授權查詢與購買不寫入使用者資料，App 依結果自行決定開放的功能。沒有套件身分（例如 Velopack 版或開發時）時一律為 `Unavailable`。

### 不依賴 WPF 的查詢

只需要查詢授權或商品資訊的主控台或背景程式安裝 `CloudyWing.DesktopKit.Store`，它只相依 `CloudyWing.DesktopKit.Core` 與 Microsoft.Extensions 的抽象套件，不會帶入 WPF。`IStoreQueryService` 與 `IStoreLicenseService` 的 `GetAppLicenseAsync` 回傳相同型別。

```csharp
IStoreQueryService store = new WindowsStoreQueryService();
StoreAppLicenseResult license = await store.GetAppLicenseAsync(cancellationToken);
```

使用相依性注入時呼叫 `AddDesktopKitStore`，它以 TryAdd 註冊 `IPackageIdentity`（`MsixPackageIdentity.Current`）與 `IStoreQueryService`。只判定套件身分時直接使用 `MsixPackageIdentity.Current`，具有套件身分時可由 `PackageFamilyName` 與 `PackageFullName` 取得套件名稱。

- 查詢取消時擲出 `OperationCanceledException`，其他失敗回傳 `Failed`，不重試。`AddDesktopKitStore` 註冊的查詢會把失敗寫入記錄；自行建立 `WindowsStoreQueryService` 時，傳入 `logger` 才會寫入。
- `WindowsStoreQueryService` 可傳入 `ownerWindowProvider` 回傳擁有者視窗代碼，回傳 0 表示沒有視窗。`AddDesktopKitWpfSystemServices` 註冊的查詢在有主視窗時綁定主視窗。WPF App 不需要另外呼叫 `AddDesktopKitStore`；先呼叫 `AddDesktopKitStore` 時，後續的 `AddDesktopKitWpfSystemServices` 不會取代已註冊的查詢，查詢不綁定主視窗。
- 專案的目標框架須為 `net10.0-windows10.0.17763.0` 或更高的 Windows 版本，`net10.0` 無法安裝這個套件。
- 主控台程式要具有套件身分，必須隨 MSIX 安裝並從套件啟動。

### 商品資訊

`IStoreQueryService.GetProductInfoAsync` 以 Store ID 查詢與目前 App 關聯的商品（App 本身與其 Add-on），取得名稱、說明與目前售價，無法查詢其他 App 的商品。WPF App 的 `IStoreQueryService` 由 `AddDesktopKitWpfSystemServices` 註冊。

```csharp
StoreProductInfoResult result = await storeQuery.GetProductInfoAsync("9XXXXXXXXXXX", cancellationToken);
if (result.Status == StoreProductInfoStatus.Available) {
    string label = $"{result.Product!.Title} {result.Product.FormattedPrice}";
}
```

| `Status` | 意義 | `Product` |
| --- | --- | --- |
| `Available` | 已取得商品資訊 | 有值 |
| `Unavailable` | 沒有套件身分 | `null` |
| `NotFound` | 查詢成功，但沒有這個 Store ID 的商品 | `null` |
| `Failed` | 呼叫 Store 失敗，例如離線或逾時 | `null` |

- `FormattedPrice` 是 Store 依使用者市場格式化的目前售價，只供顯示，不要解析為數值。
- Store ID 不分大小寫。空白時擲出 `ArgumentException`，查詢取消時擲出 `OperationCanceledException`。
- 商品查詢尚未用真實 Store 驗證。

## 可復原檔案操作

`IFileOperationService` 執行一組檔案操作並保存操作紀錄，之後可整批或逐筆還原。以 `AddDesktopKitFileOperations()` 註冊，需先呼叫 `AddDesktopKitStorage`（使用 `DesktopApp` 時入口已完成），紀錄檔保存在使用者資料目錄。刪除需要 `IRecycleBin`，由 `AddDesktopKitWpfSystemServices` 註冊 Wpf 的 `ShellRecycleBin`。沒有 `IRecycleBin` 時刪除項目失敗，原因為 `RecycleBinUnavailable`。

```csharp
services.AddDesktopKitFileOperations(options => {
    options.MaxGroups = 50;                    // 預設 50 個群組
    options.MaxAge = TimeSpan.FromDays(30);    // 預設 30 天
});

string workFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Work");
FileOperationGroup group = await fileOperations.ExecuteAsync(
    new FileOperationRequest {
        DisplayName = "整理下載資料夾",
        Operations = [
            FileOperation.CreateFolder(Path.Combine(workFolder, "Archive")),
            FileOperation.Move(Path.Combine(workFolder, "a.txt"), Path.Combine(workFolder, "Archive", "a.txt")),
            FileOperation.Delete(Path.Combine(workFolder, "old.txt"))
        ]
    },
    cancellationToken
);

FileUndoResult undone = await fileOperations.UndoGroupAsync(group.Id, cancellationToken);
```

| 操作 | 還原動作 |
| --- | --- |
| `Move`、`Rename` | 搬回原路徑或改回原名稱 |
| `Copy` | 把複本送到資源回收筒 |
| `Delete` | 從資源回收筒還原到原路徑 |
| `CreateFolder` | 資料夾為空時刪除 |

- 路徑必須是完整路徑，尾端的分隔字元會被去除（`C:\work\dir\` 與 `C:\work\dir` 相同，磁碟根目錄不受影響）。`Rename` 的新名稱不可為 `.` 或 `..`，也不可含路徑分隔字元。正向操作不覆寫既有路徑，目的已存在時該項失敗，原因為 `DestinationExists`。資料夾搬移不支援跨磁碟區，原因為 `CrossVolumeFolderMove`。
- 一組操作依序執行，某一項失敗時記為失敗並繼續後續項目，`FileOperationGroup` 以 `SucceededCount` 與 `FailedCount` 回報筆數。刪除時 Windows 無法放入資源回收筒而詢問永久刪除，使用者確認後該項不可還原（`NotUndoable`），取消則該項失敗（`UserCancelled`）。
- 還原依相反順序進行，不覆寫任何檔案。原路徑已被占用（`OriginalPathOccupied`）、結果檔案被修改（`TargetChanged`）或不存在（`TargetMissing`）、資料夾不是空的（`FolderNotEmpty`）、已還原（`AlreadyUndone`）或不可還原的項目會被略過，並記錄在 `FileUndoResult` 的略過清單，其餘項目繼續。資料夾只比對是否存在，不偵測內部變更。不提供重做。
- 操作紀錄以 `file-operations.json` 保存在使用者資料目錄，超過 `MaxGroups` 或 `MaxAge` 的群組在載入與新增時移除。紀錄寫入失敗時 `ExecuteAsync` 與還原方法擲出 `IOException`，檔案操作已執行但不會回復。紀錄檔損毀時原檔複製為 `file-operations.json.corrupt-<時間戳>`，以空紀錄繼續。`ClearHistoryAsync` 只清空紀錄，不異動任何檔案，也不清空資源回收筒。
- `FileOperationGroup.UndoableCount` 是狀態為已完成、可嘗試還原的筆數，可用來決定能否整批還原。實際還原時仍可能因檔案在之後被變更而略過。
- `ExecuteAsync` 在還有項目未完成時被取消，會擲出 `OperationCanceledException`，結果依取消的時點而定，見「[取消批次操作](#取消批次操作)」。
- `UndoGroupAsync` 的權杖在還原途中取消而還有項目未處理時，已完成的還原與重新核發的資源回收筒權杖仍會寫入紀錄，之後才擲出 `OperationCanceledException`，因此再次還原時不會重複處理已還原的項目。
- 同一個紀錄檔假設只由一個程序使用，同一程序內的執行、還原與清除紀錄依序進行。`HistoryChanged` 在紀錄改變時觸發，可能在任何執行緒，處理常式要更新畫面時自行切換到 UI 執行緒。
- `ExecuteAsync` 在背景執行緒執行檔案操作，呼叫端的 UI 執行緒不受阻塞。App 自訂的 `IRecycleBin` 可能在任何執行緒呼叫，需要特定執行緒時由實作自行切換。

### 批次進度

在 `FileOperationRequest.Progress` 指定接收端，即可取得批次進度；未指定時不回報。

```csharp
// 在 UI 執行緒建立時，處理常式也在 UI 執行緒執行
Progress<FileOperationProgress> progress = new(value =>
    ShowProgress(value.ProcessedCount, value.TotalCount, value.FailedCount));

await fileOperations.ExecuteAsync(
    new FileOperationRequest {
        DisplayName = "整理下載資料夾",
        Operations = operations,
        Progress = progress
    },
    cancellationToken
);
```

- 每次回報含總數 `TotalCount`、已處理 `ProcessedCount`、成功 `SucceededCount` 與失敗 `FailedCount`，已處理等於成功與失敗之和。
- 輪到本次執行時先回報一次已處理 0 項，之後每一項得到結果回報一次。呼叫時已取消、等待前一個操作時取消或載入紀錄失敗時不回報。某一項因取消或未預期的例外而沒有結果時不回報該項，進度停在前一次的值。
- 已處理數等於總數只代表項目處理完畢，操作紀錄可能尚未寫入。完成與否以 `ExecuteAsync` 返回為準。
- `Report` 在執行操作的背景執行緒同步呼叫，此時服務不會開始其他操作。不可在 `Report` 內同步等待同一服務的執行、還原或清除紀錄，否則互相等待；讀取操作紀錄不受影響。
- `Report` 擲出的例外（含 `OperationCanceledException`）不影響執行，也不視為取消。每次執行只以 4937（`Warning`）記錄第一次。
- 在 `Report` 內取消權杖時，於下一項開始前生效。
- `Progress<T>` 把處理常式投遞到建構時的同步內容，處理常式擲出的例外服務攔不到，投遞也可能在 `ExecuteAsync` 返回後才執行。
- App 自訂的 `IFileOperationService` 可能不支援 `Progress`。

### 讀取操作紀錄

讀取操作紀錄可用 `IFileOperationService.GetHistory()`，或注入 `IFileOperationHistoryReader` 呼叫非同步的 `GetHistoryAsync()`。第一次讀取要載入紀錄檔；這次讀取可能發生在 UI 執行緒時，使用 `GetHistoryAsync()`。

```csharp
IReadOnlyList<FileOperationGroup> history = await historyReader.GetHistoryAsync(cancellationToken);
```

- 兩種入口的排序與內容相同，紀錄檔只載入一次。
- 取消只結束本次呼叫的等待，不影響其他正在等待的呼叫端。
- 批次執行期間可以讀取，項目全部處理完之前回傳的紀錄不含該群組。群組可能在紀錄檔寫入完成前就讀得到，是否保存成功以 `ExecuteAsync` 的結果為準。紀錄尚未載入時先等待載入完成。
- 讀取紀錄檔失敗時由呼叫端取得例外，下一次呼叫會重新讀取。
- `AddDesktopKitFileOperations()` 把 `IFileOperationService` 與 `IFileOperationHistoryReader` 註冊為同一個實例；App 已註冊 `IFileOperationHistoryReader` 時保留 App 的註冊。要替換 `IFileOperationService` 時，在呼叫本方法之前註冊，此時套件不註冊 `IFileOperationHistoryReader`，需要時自行註冊。在本方法之後才註冊替換時，`IFileOperationHistoryReader` 仍指向內建服務，讀到的不是替換者的紀錄。

### 取消批次操作

取消批次操作不會自動還原已執行的項目。

| 取消的時點 | 結果 |
| --- | --- |
| 呼叫 `ExecuteAsync` 時權杖已取消，或等待前一個操作完成時取消 | 擲出取消例外，不新增紀錄，不觸發 `HistoryChanged` |
| 輪到本次執行、第一項開始之前取消 | 擲出取消例外，新增一筆所有項目皆未開始（`NotStarted`）的群組 |
| 執行途中取消，還有項目未完成 | 擲出取消例外。已執行的項目保留其狀態，其餘為 `NotStarted`。群組寫入紀錄，可用 `UndoGroupAsync` 還原 |
| 最後一項執行中或之後才取消，而該項仍執行完成 | 不擲出取消例外，照常回傳群組 |

已開始的檔案操作通常不會中斷，執行完畢後才停止，該項記為完成或失敗。只有一項操作時，開始後才取消多半會照常回傳群組。

取消後寫入紀錄檔失敗時，擲出 `IOException` 而不是取消例外。

例外不含群組識別碼，可比對執行前後的紀錄找出本次的群組。這個做法適用於同一時間只有一處執行檔案操作的 App；多處同時執行時，可能取到其他呼叫的群組。

```csharp
HashSet<Guid> previousIds = [.. fileOperations.GetHistory().Select(item => item.Id)];
try {
    await fileOperations.ExecuteAsync(request, cancellationToken);
} catch (OperationCanceledException) {
    // 還沒輪到本次執行就取消時沒有新群組，canceledGroup 為 null
    FileOperationGroup? canceledGroup = fileOperations.GetHistory().FirstOrDefault(item => !previousIds.Contains(item.Id));
    if (canceledGroup is { UndoableCount: > 0 }) {
        await fileOperations.UndoGroupAsync(canceledGroup.Id);
    }
}
```

還原呼叫不要傳入已取消的權杖，否則還原會立即取消。
