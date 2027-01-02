# Changelog

## v0.5.0

### New Features

- 執行一組檔案操作時可接收進度：設定 `FileOperationRequest.Progress` 後，每處理完一項回報總數、已處理、成功與失敗的筆數。進度全部完成不代表操作紀錄已寫入，仍以 `ExecuteAsync` 返回為準。
- 新增 `IFileOperationHistoryReader.GetHistoryAsync`，第一次讀取操作紀錄時不阻塞 UI 執行緒。
- `FileOperationGroup.UndoableCount` 提供群組中可嘗試還原的筆數。
- `TrayIconService.SetToolTip` 可在執行中更換系統匣提示文字，從任何執行緒呼叫皆可。
- `TrayMenuEntry.IsVisible` 可隱藏系統匣選單的項目、分隔線與子選單，因隱藏而相鄰的分隔線會合併。
- 重建 WebView 期間 UI 執行緒約 10 秒沒有回應時，寫出事件編號 4123 的記錄，包含最後觀測到的步驟與顯示環境。

### Changes

- `IFileOperationService.ExecuteAsync` 改在背景執行緒執行檔案操作。`HistoryChanged` 事件與 App 自訂的 `IRecycleBin` 可能在背景執行緒被呼叫，處理常式要更新畫面時需自行切換到 UI 執行緒。
- 以新版範本產生的 App，登記到 `IBusyCoordinator` 的作業進行中時不能套用更新。既有 App 呼叫 `AddDesktopKitBusyUpdateApplyGate` 即可取得相同行為。
- 提高相依套件的最低版本，App 直接參考較低版本時需一併提高：
  - `MudBlazor` 9.17.0
  - `Microsoft.Web.WebView2` 1.0.4443.33
  - `bunit` 2.16.3，並帶入 `AngleSharp` 1.11.3、`AngleSharp.Css` 1.6.1 與 10.0.16 版的 `Microsoft.AspNetCore.Components` 系列套件。只影響使用 `CloudyWing.DesktopKit.Testing.Components` 的測試專案。

### Bug Fixes

- 修正系統匣提示文字超過 127 個字元時圖示無法顯示，改為截短。
- 修正 App 關閉途中由其他執行緒呼叫系統匣成員時擲出例外。此時顯示圖示與氣泡的方法回傳 `false`，其他成員沒有作用。

## v0.4.0

### New Features

- 新增 `FileDropZone` 元件，接收從檔案總管拖入的檔案與資料夾並回報完整路徑，可限制副檔名或停用。以系統管理員身分執行的 App 無法接收檔案總管的拖放，這是 Windows 的限制。
- 新增 `IMultiFileDialogService.PickFilesAsync`，可一次選取多個檔案。
- 新增 `IFileLauncher`，以系統預設程式開啟檔案，或在檔案總管中選取檔案。可開啟的副檔名以 `ExternalLauncherOptions.AllowedFileExtensions` 設定，預設全部拒絕。
- `SaveFilePickerOptions.IsOverwritePromptEnabled` 設為 `false` 時，另存新檔選到既有檔案不詢問是否取代。預設仍會詢問。
- 新增 `CloudyWing.DesktopKit.Store` 套件，不依賴 WPF，主控台程式也能查詢 Store 授權與商品的名稱、說明、目前售價。`CloudyWing.DesktopKit.Wpf` 會一併帶入此套件。授權與商品查詢尚未用真實 Store 驗證。
- 範本的 MSIX 打包可用 `MsixLanguages` 指定多個語言，並可用 `MsixConsoleProject` 附帶一個主控台程式，安裝後以指令名稱啟動。安裝後的指令與檔案拖放尚未實際安裝驗證。

### Changes

- 沒有主視窗時也會實際查詢 Store 授權，不再直接回傳失敗。購買 Add-on 仍需要主視窗。
- 開啟網址或資料夾失敗的記錄只寫例外類型與錯誤碼，不再包含網址與路徑。
- 下列記錄改用新的事件編號，依編號篩選記錄的 App 需一併更新。訊息與等級不變。

  | 記錄 | 舊編號 | 新編號 |
  | --- | --- | --- |
  | 讀取 Store 授權失敗 | 4861 | 4865 |
  | 要求 Store 購買失敗 | 4862 | 4867 |
  | 檔案操作與操作紀錄 | 4871 至 4876 | 4931 至 4936 |
  | 視窗位置儲存失敗或逾時 | 4873 | 4877 |
  | 防止睡眠的要求與解除 | 4881 至 4884 | 4941 至 4944 |
  | 無法讀取或變更 StartupTask | 4851 | 4853 |
  | `CloudyWing.DesktopKit.Hosting` 的啟動與關閉 | 自動產生 | 4951 至 4956 |

### Bug Fixes

- 修正 App 啟動後可能一直顯示「正在啟動…」，調整視窗大小才恢復。偵測到畫面停在舊內容時會自動補畫，可用 `WebViewHostOptions.IsFrameRecoveryEnabled` 關閉。
- 修正關閉螢幕再喚醒時頁面重新載入，未儲存的輸入遺失。螢幕配置沒變且畫面正常時不再重建 WebView。畫面已失效的視窗改為最後一次螢幕變更後 10 秒才重建，恢復前的空白時間比先前長。從睡眠喚醒與解除鎖定仍會重建。
- 修正引用套件樣式時，日期選擇器每列只排 6 天而與星期標題錯位，以及標籤的關閉鈕、開關與輸入欄位清除鈕的錯位。曾自行加寬日曆容器的 App 請移除該樣式，否則每列會變成 8 天。
- 修正永久的 Add-on 授權回傳 9999 年的到期時間，改為 `null`。
- 修正以範本產生專案後，在專案檔修改 `MsixIdentityName`、`MsixPublisher` 與 `MsixPublisherDisplayName` 沒有生效。既有專案需以新版範本的 `Packaging/Msix.targets` 取代原檔。

## v0.3.0

### New Features

- 可允許網頁連線到區域網路與本機網路服務：`WebViewPermissions` 新增 `LocalNetwork` 與 `LoopbackNetwork`，兩者互相獨立。預設仍一律拒絕。
- `FilePickerOptions.SuggestedFileName` 可在開啟檔案對話框預先填入檔名。
- `MainWindowStepOptions` 新增 `IconUri` 與 `StartupLocation`，可設定預設主視窗的圖示與第一次顯示的位置。圖示載入失敗時記錄警告並繼續啟動，使用自訂視窗的 App 不受影響。
- `DesktopAppSession.CaptureWindow` 可只擷取受測 App 的主視窗，蓋在上面的其他視窗不會出現在影像中。
- 桌面 UI 測試支援以最小化啟動的 App，涵蓋縮到工作列與縮到系統匣：`LaunchMinimized` 啟動 App 並確認為最小化，`MainWindowState` 查詢視窗狀態，`RestoreMainWindow` 還原視窗並等待畫面載入。受測 App 需使用 0.3.0 以上的 `CloudyWing.DesktopKit.Hosting`。

### Changes

- 提高相依套件的最低版本，App 直接參考較低版本時需一併提高：
  - `Microsoft.Web.WebView2` 1.0.4402.50
  - `MudBlazor` 9.16.0
  - `bunit` 2.15.2
  - `Microsoft.Extensions.*` 與 `System.Security.Cryptography.ProtectedData` 10.0.16

## v0.2.0

### New Features

- 登出或關機時可等待進行中的作業：設定 `WindowCloseOptions.SessionEndingShutdownTimeout` 後，在時限內等待作業與 `ShutdownAsync` 完成，縮到系統匣時同樣適用。預設不啟用，行為與 v0.1.0 相同。Windows 約 5 秒後會顯示阻擋關機的畫面或終止程式，建議設在 5 秒以內。
- 作業進行中可允許按下套用更新：`BusyCoordinatorUpdateApplyGateOptions.WaitForBusyOperations` 開啟後，按下套用會等待進行中的作業結束。預設關閉。
- 新增選用介面 `IAcceptingMonitor`，協調器停止或恢復接受作業時觸發 `AcceptingChanged`，由 `BusyCoordinator` 實作。
- `DesktopAppOptions.StartUpdateServiceOnStartup` 開啟後，啟動流程會直接啟動更新服務，隱藏到系統匣啟動時也會檢查更新。預設關閉。
- 更新提示新增 `ShowWhenAvailable`，尚未下載新版時也可顯示提示。預設關閉。
- 更新設定面板可隱藏更新模式選項，使用者已儲存的下載模式仍然生效。
- `FileLoggerOptions.ExceptionFormatter` 可自訂例外寫入記錄檔的內容。
- 關於區塊設定 `DataDirectory` 後，顯示開啟資料資料夾的按鈕。
- `WindowCloseOptions.NoticeTitle` 可設定關閉流程提示框的標題。

### Changes

- 關閉逾時、關閉失敗與系統匣圖示無法顯示的提示框改用警告圖示。使用 `DesktopApp` 時，標題預設為 App 的顯示名稱。

### Bug Fixes

- 修正更換更新來源後，仍可能下載或套用舊來源的更新。由 v0.1.0 升級時留下、尚未套用的更新沒有來源可確認，會刪除後重新下載。
- 修正取消檢查更新或下載後，畫面顯示過時的新版資訊，或顯示的版本與按下載取得的版本不同。
- 修正使用 `DesktopApp` 時，單一執行個體的通知管道建立失敗，或啟用處理常式擲出例外時，沒有寫入記錄。

## v0.1.0

### New Features

- 新增 `CloudyWing.DesktopKit.Core` 核心套件，不依賴 Blazor、MudBlazor 與 WPF：
  - 原子檔案儲存，含樂觀並行、損毀判別、只在檔案不存在時寫入與取代前備份。
  - 泛型 JSON 設定儲存，含設定檔版本遷移與出廠範本。
  - 使用者資料目錄與輪替檔案記錄。
  - 忙碌狀態協調，含依作業鍵觀察進行中的作業，以及具名作業的進度回報與個別取消。
  - 診斷資訊與組件版本字串。
  - 原生服務介面（檔案對話框、剪貼簿與外部啟動）、使用者通知介面，以及畫面內通知與確認對話框的核心服務，確認對話框與訊息對話框的按鈕文字分別以 `ConfirmOptions` 與 `MessageOptions` 指定。
  - 繁體中文與英文兩種語系的介面文字，可登錄 App 的資源來源覆寫內建文字或加入其他語言。
- 新增 `CloudyWing.DesktopKit.Security` 套件，以 Windows DPAPI 保護位元組與字串，字串格式為 `dpapi:` 加 Base64。只支援 Windows。
- 新增 `CloudyWing.DesktopKit.Updates` 更新套件，不依賴 Blazor 與 WPF：
  - Velopack 包裝與更新狀態機，含自動下載與手動下載兩種模式、版本說明，失敗狀態標示失敗發生在檢查或下載。
  - 套用前檢查與 Hook、啟動檢查、選用的定時檢查與關閉時套用。
  - 檔案型的更新偏好儲存，以及以忙碌狀態協調器判定的更新套用閘門。
- 新增 `CloudyWing.DesktopKit.MudBlazor` 套件：
  - 共用調色盤（主色可由 App 覆寫）、選用的繁體中文字型，以及主題模式偏好與檔案型儲存、主題選擇元件與 AppBar 主題選單。
  - 基底 CSS、App 外殼與版面骨架（`AppLayout`、`PageHeading`）。
  - 設定區塊（外觀、關閉行為、開機自動啟動）、忙碌指示與作業進度清單、關於與診斷區塊。
  - 確認對話框橋接元件與錯誤畫面元件。
- 新增 `CloudyWing.DesktopKit.Updates.MudBlazor` 套件，提供更新設定面板（含更新模式選擇與版本說明）、AppBar「可套用」更新提示與啟動觸發元件。
- 新增 `CloudyWing.DesktopKit.Wpf` WPF 宿主套件，不依賴 MudBlazor 與 Velopack，只支援 Windows：
  - BlazorWebView 宿主與外部連結策略、WebView 權限（預設拒絕）、WebView2 Runtime 檢查與啟動失敗處理。
  - 標題列深淺色、單一執行個體（含啟動參數傳遞）、WebView 重建與路由還原；視窗由隱藏狀態還原時不等防抖，立即重建。
  - 系統匣、關閉流程（可等待忙碌狀態協調器）與全域未處理例外攔截。
  - 系統匣右鍵選單：`TrayIconOptions.MenuItems` 在「開啟」與「結束」之間加入自訂項目（`TrayMenuItem`、`TrayMenuSeparator`），支援停用、勾選與一層子選單，`MenuOpening` 在每次開啟選單前更新項目。
  - 系統服務實作（檔案對話框、剪貼簿、外部啟動、系統匣通知）、開機自動啟動、啟動時最小化、工作目錄修正、視窗位置與大小記憶、作業期間防止睡眠。
- 新增 `CloudyWing.DesktopKit.Hosting` 套件，以 `DesktopApp` 組裝啟動與關閉流程，只支援 Windows：
  - 依固定順序執行 Velopack、WebView2 Runtime 檢查、工作目錄修正、等待前一程序結束、單一執行個體、啟動失敗處理、Generic Host、全域未處理例外攔截、主視窗、視窗位置還原與初次顯示，關閉時依固定順序停止與釋放。
  - 多數步驟可關閉或取代，另有四個掛鉤，可指定介面語系。
  - 啟動完成標記與使用者資料目錄的環境變數導向，供 UI 測試使用。
  - `VelopackStepOptions.StartupRegistrationValueName` 設定後，在 Velopack 解除安裝前移除指向本程式的開機自動啟動值；Wpf 套件新增 `StartupRegistration.TryDisableIfMatchesExecutable()`。
  - 繪圖執行緒失效後以新程序重新啟動：偵測 WPF 繪圖失效例外與 UI 執行緒停止回應，等待進行中的作業後啟動新程序並結束舊程序，次數上限與選項見 `DesktopAppOptions.RenderFailureRecovery`，`DesktopApp.RenderFailureRestartTrigger` 提供重啟來源；Wpf 套件新增 `GlobalExceptionOptions.RenderFailureHandler` 與 `WindowCloseController.IsExitInProgress`。
- 新增 `CloudyWing.DesktopKit.Testing.Components` 套件，提供 bUnit 元件測試支援 `ComponentTestBase`、`ElementQueries` 與 `TemporaryDirectory`，不依賴特定測試框架。
- 新增 `CloudyWing.DesktopKit.Testing.Desktop` 套件，提供 FlaUI 桌面 UI 測試支援：以暫存資料目錄啟動 App、等待啟動完成標記、依名稱與型別等待元素、讀取 WebView 內對話框文字、關閉並等待處理序結束、截圖與可重試的暫存目錄清理。不依賴特定測試框架，只支援 Windows。
- 新增 `CloudyWing.DesktopKit.Templates` 專案範本套件（`desktopkit-wpf`），產生以 `DesktopApp` 啟動、介面採用 MudBlazor 的 WPF Blazor Hybrid App，含版面骨架、主題切換、設定頁、關於頁與 DPI 資訊清單。
- 新增 MSIX 版支援：
  - `IPackageIdentity` 偵測套件身分，`DesktopApp` 在有套件身分時把使用者資料目錄放在套件的 `LocalCache`（`UserDataDirectoryOptions.LocalApplicationDataRoot`）。
  - 更新階段新增 `UpdatePhase.ManagedByStore`，MSIX 版由 Microsoft Store 更新，不檢查也不下載 Velopack 更新，設定面板只顯示目前版本與狀態。
  - 開機自動啟動以 `StartupRegistrations.Create` 依套件身分選擇 `Run` 登錄機碼或 StartupTask，`IStartupRegistration` 提供非同步的狀態查詢、啟用與停用，`StartupRegistrationState` 新增 `DisabledByUser`、`DisabledByPolicy` 與 `EnabledByPolicy`。`DesktopApp.IsStartupTaskActivation` 與 `StartMinimizedOptions.StartMinimizedOnStartupTask` 讓開機啟動可最小化顯示。
  - `IStoreLicenseService` 查詢 App 與 Add-on 授權並發起購買，Wpf 套件提供 `WindowsStoreLicenseService`。
  - 專案範本與範例宿主加入 MSIX 打包（`dotnet publish -p:GenerateMsix=true`），CI 增加範本的 MSIX 打包檢查。
- 新增可復原的檔案操作：`IFileOperationService` 執行移動、重新命名、複製、刪除到資源回收筒與建立資料夾，保存操作紀錄並可整批或逐筆還原，還原不覆寫既有檔案。Wpf 套件提供 `ShellRecycleBin`，範例宿主新增「可復原操作」頁。
- 新增執行期切換介面語言：`IUICultureService` 切換後立即生效並保存於 `ui-culture.json`，下次啟動時優先於 `DesktopAppOptions.UICulture`，選擇跟隨系統時使用 Windows 顯示語言。`AppShell` 在切換後重建路由子樹，範例宿主的語言設定改用此服務。
  - `IUICultureService.SystemCulture` 提供 Windows 顯示語言，語言選擇介面可據此在使用者從未選擇、App 指定了不同預設語言時，以實際生效的語言作為選取項。
- `StartupSettingsSection` 新增 `DisabledBy` 參數（`StartupDisabledBy.User` 或 `Policy`），未提供 `DisabledReason` 時依 UI 語系顯示內建的停用說明。
- DesktopKit 自己寫入的檔案（檔案操作紀錄、主題與更新偏好、視窗位置、繪圖失效重啟紀錄）固定 JSON 鍵名與列舉字串，不受 App 的序列化設定與程式碼混淆影響。
