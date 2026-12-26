# 外殼、設定區塊與關於頁

本篇說明 App 外殼、版面骨架、設定頁區塊與更新元件的參數與行為、主題設定，以及關於與診斷區塊。

## 元件說明

「[放入元件](getting-started.md#放入元件)」範例中各元件的參數與行為如下。

- `AppShell` 組合 `MudPopoverProvider`、`MudDialogProvider`、`MudSnackbarProvider`、確認對話框的橋接元件 `PromptBridge` 與 `Router`。`AppAssembly` 必填，`AdditionalAssemblies` 可加入其他含路由頁面的組件，`DefaultLayout` 指定預設 layout，`NotFound` 以 `RenderFragment` 傳入找不到路由時的內容，未指定時顯示「找不到這個頁面。」。`DesktopKitThemeProvider` 由 App 自行放置。需要 `PageTitle` 或 `HeadContent` 時，在 `BlazorWebView.RootComponents` 另外把 `HeadOutlet` 掛到 `head::after`。容器內有 `IUICultureService` 時，`AppShell` 在語言切換後重建 `Router` 的整個子樹，頁面與 layout 重新初始化，未儲存的欄位與捲動位置不保留，存於服務內的狀態保留；Popover、Dialog、Snackbar 與確認對話框不重建，已開啟的對話框不會關閉。沒有註冊 `IUICultureService` 時行為不變。切換語言的方式見「[介面文字語系](localization.md#執行期切換語言)」。
- `AppLayout` 由左至右排列 AppBar 的導覽開關、標題、`AppBarContent`、`BusyIndicator`、`UpdateIndicator` 與 `ThemeModeMenu`，左側為導覽，內容區預設以 `PageErrorBoundary` 包住（見「[錯誤畫面](prompts-and-errors.md#錯誤畫面)」）。`Title` 是 AppBar 標題，`NavItems` 是 `AppNavItem` 清單（文字、位址、圖示，另可指定比對方式與停用）。`Version` 有值時導覽底部顯示 `v{Version}`，`AboutHref` 有值時該版本號可點擊並前往該位址。`ShowBusyIndicator` 與 `ShowThemeMenu` 預設為 `true`，`MaxWidth` 預設為 `MaxWidth.Large`，`WrapInErrorBoundary` 預設為 `true`。導覽項目不會因作業進行中而停用。左側導覽在視窗寬度大於 MudBlazor 的 `Md` 斷點時固定顯示，窄於該斷點時改為覆蓋在內容上方的抽屜，預設關閉，由 AppBar 的導覽開關開啟。`AppLayout` 是一般元件，在 App 自己的 layout 中呼叫（見「[放入元件](getting-started.md#放入元件)」的範例）。
- `AppBarContent` 與忙碌指示、更新提示、主題選單共用 AppBar 右側，空間有限。窄版（寬度 600px 以下）時，套件內建的三項會縮為 44×44 的圖示鈕，`AppBarContent` 也建議只放同尺寸的圖示鈕。
- `PageHeading` 顯示頁面標題與一句 `Description`，標題列右側的 `ChildContent` 可放頁面層級的動作。
- `UpdateStartup` 在首次繪製後啟動更新服務。「自動檢查更新」開啟時檢查一次更新，並依選項建立定時檢查；關閉時只能從設定面板手動檢查。隱藏到系統匣啟動時畫面不會繪製，因此到視窗第一次顯示才啟動，需要隱藏時也檢查見「[隱藏啟動時檢查更新](updates.md#隱藏啟動時檢查更新)」。
- `UpdateReadyIndicator` 在新版下載完成後顯示「vX 可套用」的圖示按鈕，窄版時只顯示圖示，點擊後導覽到 `Href`。`LabelFormat` 與 `AriaLabelFormat` 可覆寫按鈕文字與可存取名稱，未設定時使用目前 UI 語系的預設格式（繁體中文為 `"v{0} 可套用"` 與 `"{0}，前往設定"`）。`ShowWhenAvailable="true"` 時，發現新版但尚未下載的 `Available` 階段也會顯示，適合手動下載模式；按鈕文字以 `AvailableLabelFormat` 覆寫，預設為「v{0} 可更新」。下載期間不顯示。
- `UpdateSettingsPanel` 顯示目前版本、「自動檢查更新」開關、更新模式（「自動背景下載」或「由我按下才下載」），以及依更新階段變化的狀態區。MSIX 版（`ManagedByStore` 階段）不顯示開關與更新模式，只顯示目前版本與「由 Microsoft Store 更新」，見「[MSIX 版由 Microsoft Store 更新](updates.md#msix-版由-microsoft-store-更新)」。有新版時顯示版本說明；新版尚未下載時（手動模式發現新版，或自動模式取消下載後）提供「下載」與「取消」，下載中顯示進度與「取消」，下載完成後只提供「套用並重新啟動」，按下後按鈕停用並顯示 `RestartingText`（預設依 UI 語系，繁體中文為「正在重新啟動…」），套用沒有開始時（例如被套用閘門拒絕）恢復可按。`ShowDownloadMode` 設為 `false` 時不顯示更新模式，適合由 App 固定下載方式的情況，見「[固定下載模式](updates.md#固定下載模式)」。面板底部的 `ChildContent` 可放 App 專屬的設定，例如自訂更新來源的輸入欄。
- `UpdateSettingsPanel` 的狀態文字都是參數，例如 `UpToDateTextFormat`、`AvailableTitleFormat`、`DownloadProgressFormat`、`ReadyTitleFormat`，格式中的 `{0}` 代入版本。`StatusTextSelector` 接收 `UpdateState`，回傳的文字會取代 `NotInstalled`、`Idle`、`Checking`、`Applying`、`Failed` 與 `ManagedByStore` 階段的狀態文字，回傳 `null` 時使用預設文字。`Failed` 階段的預設文字依 `UpdateState.FailureKind` 加上前綴，`Check` 為「無法檢查更新」，`Download` 為「無法下載更新」，`None` 為「更新失敗」。`UpdateService` 建立的失敗狀態都會設定 `FailureKind`，App 自行建立 `Failed` 狀態時需設定它才會顯示對應的前綴。文字參數未傳入時使用目前 UI 語系的文字，傳入任何字串（含空字串）都原樣顯示，語系見「[介面文字語系](localization.md#介面文字語系)」。
- `ThemeModeSelector` 是提供「跟隨系統」「淺色」「深色」三個選項的切換按鈕組，選擇後經已註冊的 `IThemePreferenceStore` 儲存。畫面上需有 `DesktopKitThemeProvider` 才會實際換色，沒有時選擇仍會儲存，但畫面色彩不變。
- `ThemeModeMenu` 是 AppBar 上的圖示選單，圖示反映目前的主題模式，選項與 `ThemeModeSelector` 相同。`AppLayout` 已包含它，單獨使用時需要 `MudPopoverProvider`，`AppShell` 已包含。
- `AppearanceSettingsSection`、`CloseBehaviorSettingsSection<TValue>` 與 `StartupSettingsSection` 是設定頁的區塊，不含儲存按鈕。`AppearanceSettingsSection` 內含 `ThemeModeSelector`，選擇後直接經 `ThemeService` 套用與儲存，只提供 `Title`、`Description`、`Label` 文字參數，未傳入時使用目前 UI 語系的文字。另外兩個區塊只負責畫面，變更透過 `ValueChanged` 等回呼交給 App，保存中與保存失敗以 `Saving`、`ErrorText` 傳回，接法見「[系統匣與關閉流程](wpf-host.md#系統匣與關閉流程)」與「[開機自動啟動、啟動時最小化與工作目錄](system-services.md#開機自動啟動啟動時最小化與工作目錄)」。
- `FileDropZone` 接收從檔案總管拖進來的檔案與資料夾，以 `OnDropped` 回報完整路徑。它只回報路徑，不讀取內容，也不開啟任何項目。
  - 需要由 `BlazorWebViewHost` 承載，容器另需 `IFileDropRegistry`（`AddDesktopKitMudBlazor` 已註冊）。一個服務容器只支援一個接收拖放的 WebView。
  - `AllowedExtensions` 是接受的副檔名（含前置點，不分大小寫），未指定時接受任何副檔名。副檔名限制不套用到資料夾。格式不合時擲出 `ArgumentException`。`AllowFolders` 預設為 `true`。
  - `OnDropped` 的 `FileDropResult` 分為 `Accepted` 與 `Rejected`。`Accepted` 的每一項是 `FileDropItem`，提供 `Path` 與 `IsFolder`。`Rejected` 的每一項只提供名稱 `Name` 與原因 `Reason`。原因為 `ExtensionNotAllowed`（副檔名不符）、`FolderNotAllowed`（不接受資料夾）或 `PathUnavailable`（沒有磁碟路徑，例如從壓縮檔或郵件附件直接拖出）。
  - `Disabled` 停用拖放區。`Text` 覆寫預設文字，`ChildContent` 取代整個內容，`Class` 與 `DragOverClass` 附加樣式。
  - 檔案拖放由宿主在 WebView 容器上接收。App 在視窗等外層以 `Preview` 事件處理並設定 `Handled` 時，宿主不再處理；宿主處理檔案拖放後會設定 `Handled`，外層的 `DragOver`、`Drop` 等非 `Preview` 事件收不到。非檔案的拖曳不設定 `Handled`，但 `Effects` 會先設為 `None`，App 要接受時在外層的事件重新設定。頁面上沒有拖放區時，容器的 `AllowDrop` 維持原狀。
  - 以系統管理員身分執行的 App 無法接收一般權限程式（包括檔案總管）拖進來的檔案。
  - 不使用 `FileDropZone` 而要自訂拖放區時，實作 `IFileDropTarget` 並以 `IFileDropRegistry.Attach` 登記，釋放回傳值即取消登記。

  ```razor
  <FileDropZone AllowedExtensions="@DropExtensions" OnDropped="HandleDropped" />

  @code {
      private static readonly string[] DropExtensions = [".txt", ".xlsx"];
      private IReadOnlyList<string> paths = [];

      private void HandleDropped(FileDropResult result) {
          paths = [.. result.Accepted.Select(item => item.Path)];
      }
  }
  ```

- `BusyIndicator` 與 `OperationProgressList` 顯示具名作業的進度，見「[忙碌狀態協調](busy-and-operations.md#忙碌狀態協調)」。`AboutSection` 顯示版本、診斷資訊與第三方授權聲明，見「[關於與診斷](#關於與診斷)」。

## 主題

`DesktopKitThemeProvider` 的 `UseTraditionalChineseFonts` 預設為 `false`。設為 `true`（或 `DesktopKitThemeOptions` 的 `UseTraditionalChineseFonts`，傳給 `DesktopKitTheme.Create`）時，所有字級的字型家族依序為 Roboto、Microsoft JhengHei UI、Microsoft JhengHei、Helvetica、Arial 與 sans-serif。套件不載入字型檔，Roboto 只在系統已安裝時生效。指定 `Theme` 時此旗標被忽略。

預設主色在淺色模式為 `#dc2626`、深色模式為 `#fb923c`。App 可用 `DesktopKitThemeProvider` 的 `PrimaryLight`、`PrimaryDark`（或 `DesktopKitThemeOptions` 的 `PrimaryLight`、`PrimaryDark`）覆寫，兩種模式各自獨立。色彩接受十六進位（例如 `#1976d2`）、`rgb()` 與 `rgba()` 格式，具名色（例如 `blue`）會擲出 `ArgumentException`。Secondary 由 `SecondaryLight` 與 `SecondaryDark` 指定，未指定時使用 MudBlazor 預設值。覆寫主色時，主色上的文字色維持套件預設（淺色 `#ffffff`、深色 `#111827`）；需要完整控制主色與其文字色時，由 App 自行建立 `MudTheme` 傳入 `Theme`。

## 關於與診斷

`AboutSection` 顯示應用程式名稱與版本、建置資訊、診斷資訊與第三方授權聲明，可放在任何頁面。`AppLayout` 的 `AboutHref` 指向放置它的頁面時，導覽底部的版本號會連到該頁。

```razor
@page "/about"
@using System.IO
@inject UserDataDirectory DataDirectory

<MudStack Spacing="4" Class="page-stack">
    <PageHeading Title="關於與診斷" Description="檢視版本與建置資訊，並取得問題排查所需的診斷資料。" />
    <AboutSection AppName="我的 App"
                  Version="@ApplicationVersion.FromAssembly(typeof(App).Assembly)"
                  BuildItems="@buildItems"
                  LogDirectory="@logDirectory"
                  Notices="@notices" />
</MudStack>

@code {
    private static readonly IReadOnlyList<DiagnosticItem> buildItems = [
        new() { Label = "建置日期", Value = "2026-05-01" },
        new() { Label = "建置 Commit", Value = "a1b2c3d" }
    ];

    private static readonly IReadOnlyList<ThirdPartyNotice> notices = [
        new() { Name = "MudBlazor", Version = "9.16.0", License = "MIT", NoticeText = "MIT License ..." }
    ];

    private string logDirectory = "";

    protected override void OnInitialized() {
        logDirectory = Path.Combine(DataDirectory.FullPath, "logs");
    }
}
```

| 參數 | 說明 |
| --- | --- |
| `AppName`、`Version` | 必填。版本以 `v{Version}` 顯示在名稱旁，並列在「目前版本」列 |
| `BuildItems` | `DiagnosticItem`（標籤與內容）清單，例如建置日期與 commit，由 App 決定，顯示在「目前版本」之後。空清單時只顯示版本 |
| `LogDirectory` | 記錄資料夾的完整路徑，未設定時診斷資訊不含該列，「開啟記錄資料夾」停用並顯示說明 |
| `DataDirectory` | 資料資料夾的完整路徑，設定後在「開啟記錄資料夾」旁顯示「開啟資料資料夾」，未設定或未註冊 `IExternalLauncher` 時不顯示。路徑不列入診斷資訊，資料夾不存在時只顯示訊息，不會建立 |
| `AdditionalDiagnosticItems` | 接在預設診斷欄位之後的 `DiagnosticItem` 清單，一併顯示與複製 |
| `Notices` | `ThirdPartyNotice`（`Name`、`Version`、`License`、`NoticeText`）清單，沒有項目時不顯示授權卡片 |
| 文字參數 | `VersionLabel`、`CopyButtonText`、`OpenLogsButtonText`、`OpenDataDirectoryButtonText`、`DiagnosticsTitle`、`DiagnosticsDescription`、`NoticesTitle`、`NoticesDescription`、`ExpandAllText`、`CollapseAllText`。未傳入時使用目前 UI 語系的文字 |

- 診斷資訊依序為版本、作業系統、.NET 版本與記錄資料夾，欄位名稱依目前 UI 語系顯示（英文為 "Version"、"Operating system"、".NET version" 與 "Log folder"），畫面上的列表與複製的文字是同一份清單。`DiagnosticInfo.CreateDefault(version, logDirectory)` 建立這份預設清單，`DiagnosticInfo.Format(items)` 把清單轉成每列「標籤: 內容」的文字，兩者也可在區塊之外使用。
- `ApplicationVersion.FromAssembly(assembly)` 讀取組件的資訊版本並去除「+」之後的建置中繼資料，組件沒有資訊版本時使用組件版本的前三段。App 傳入自己的主組件，例如 `typeof(App).Assembly`。
- 「複製診斷資訊」需要 `IClipboardService`（`AddDesktopKitWpfSystemServices` 註冊，見「[原生服務介面](system-services.md#原生服務介面)」），未註冊時不顯示按鈕。複製成功或失敗都以 Snackbar 告知，需要 `MudSnackbarProvider`，`AppShell` 已包含。
- 「開啟記錄資料夾」需要 `IExternalLauncher`（見「[外部啟動](system-services.md#外部啟動)」），未註冊時不顯示按鈕。資料夾不存在時先建立再開啟；`LogDirectory` 不是完整路徑時不建立資料夾。建立失敗或開啟失敗時以 Snackbar 說明，訊息依原因區分：路徑無效（例如相對路徑）時說明資料夾路徑無效，找不到資料夾時請使用者確認該位置存在且是資料夾，其他失敗時請使用者再試一次。
- 授權卡片的每個套件是一個預設收合的項目，標題顯示名稱、版本與授權名稱，展開後顯示 `NoticeText` 並保留換行。卡片右上角的按鈕在「全部展開」與「全部收合」之間切換。
