# WPF 宿主

本篇說明 `CloudyWing.DesktopKit.Wpf` 的 BlazorWebView 宿主、單一執行個體、WebView 重建、系統匣與關閉流程、全域未處理例外，以及繪圖執行緒失效後換新程序。

## WPF 宿主與外部連結

`CloudyWing.DesktopKit.Wpf` 以程式碼建立 BlazorWebView，並處理外部連結與 WebView2 使用者資料夾。`AddDesktopKitWpf` 註冊 BlazorWebView 需要的服務，取代 `AddWpfBlazorWebView`。

```csharp
services.AddLogging();
services.AddDesktopKitWpf(options => {
    options.AreDevToolsEnabled = true;   // 啟用 BlazorWebView 的開發人員工具，預設關閉
});
```

在主視窗建構函式內建立宿主。`WebViewHost` 是 XAML 中放置 WebView 的 `Grid`，`loggerFactory` 是從服務容器取得的 `ILoggerFactory`。

```csharp
WebViewHostOptions options = new() {
    // Razor 的根元件（含 <Router> 的元件），必須實作 IComponent
    RootComponentType = typeof(Components.Routes.App),
    ExternalLinks = ExternalLinkMode.OpenInDefaultBrowser
};
BlazorWebViewHost host = new(WebViewHost, serviceProvider, options, loggerFactory.CreateLogger<BlazorWebViewHost>());
host.Start();
```

- `serviceProvider` 可以來自 `ServiceCollection.BuildServiceProvider()`，也可以是 Generic Host 的 `IHost.Services`。使用 `DesktopApp` 時由入口建立、啟動並釋放 Generic Host；自行組裝時由 App 負責建立、啟動與釋放。
- `HostPage` 預設為 `wwwroot/index.html`，`RootSelector` 預設為 `#app`。
- `UserDataFolder` 未設定時，BlazorWebView 使用 `%LocalAppData%\<進入點組件名稱>.WebView2`。使用 `DesktopApp` 時，具備 MSIX 套件身分或導向資料目錄的情況會由入口改設為資料目錄下的 `webview2` 資料夾，見「[原子設定儲存與資料目錄](storage-and-security.md#原子設定儲存與資料目錄)」。設定時會先建立資料夾，無法建立時例外原樣擲出，不會改用預設位置。
- 選項不合法時，建構 `BlazorWebViewHost` 會擲出例外。`Start()` 只能呼叫一次。
- 視窗關閉時呼叫 `host.Dispose()`，會取消對系統事件的訂閱。

容器註冊了 `IFileDropRegistry` 且頁面上有登記的拖放目標時，宿主在 `WebViewHost` 容器上接收檔案拖放，WebView 重建時舊的目標一併取消登記。用法見「[元件說明](shell-and-components.md#元件說明)」的 `FileDropZone`。

外部連結的處理方式由 `ExternalLinkMode` 決定。App 自身網域內的導覽不受影響。

| 值 | 行為 |
| --- | --- |
| `OpenInDefaultBrowser`（預設） | `http` 與 `https` 網址交給預設瀏覽器開啟，`mailto:`、`file:` 與自訂通訊協定等其他網址一律取消 |
| `Cancel` | 取消載入，不開啟任何頁面 |
| `OpenInWebView` | 在 WebView 內開啟，只適用於完全可信的網址 |

### WebView2 Runtime 檢查

`WebView2RuntimeGuard.EnsureAvailable` 查詢可用的 WebView2 瀏覽器版本，WebView2 Runtime 或已安裝的 Microsoft Edge 預覽通道都算可用。找不到時顯示說明與官方下載頁網址（純文字，不可點擊），再以結束碼結束程式，並回傳 `false`。回傳 `false` 時，呼叫端必須立即返回。

```csharp
protected override void OnStartup(StartupEventArgs e) {
    base.OnStartup(e);

    if (!WebView2RuntimeGuard.EnsureAvailable()) {
        return;
    }

    // 建立服務容器與主視窗
}
```

- 標題、內文、下載頁網址與結束碼可由 `WebView2RuntimeOptions` 覆寫，預設文字依 UI 語系顯示繁體中文或英文，結束碼預設為 `-1`。`DownloadUrl` 為空白時不顯示下載頁網址。
- 建議在 `OnStartup` 開頭、建立服務容器與主視窗之前呼叫。`Application` 尚未建立時（例如在 `Main` 內）呼叫，程式以 `Environment.Exit` 結束，不會執行 `finally` 與 `Dispose`。
- 偵測時發生缺少 Runtime 以外的例外會原樣擲出，不視為缺少 Runtime。
- 使用 `DesktopApp` 時，入口在啟動開頭執行這項檢查，找不到 Runtime 就停止啟動。選項寫在 `DesktopAppOptions.WebView2Runtime`，`IsEnabled = false` 略過檢查。

### WebView 權限

網頁向 WebView 要求權限（例如地理位置、攝影機）時，`BlazorWebViewHost` 預設一律拒絕，不會顯示提示。App 需要的權限以 `AllowedPermissions` 指定。

```csharp
WebViewHostOptions options = new() {
    RootComponentType = typeof(Components.Routes.App),
    AllowedPermissions = WebViewPermissions.Microphone | WebViewPermissions.Geolocation
};
```

- `WebViewPermissions` 是旗標列舉，涵蓋麥克風、攝影機、地理位置、通知、其他感測器、剪貼簿讀取、多檔自動下載、檔案讀寫、自動播放、本機字型、MIDI 系統專用訊息、視窗管理、持久儲存、區域網路與本機網路服務。未列入的權限種類（包含 WebView2 日後新增的種類）一律拒絕。
- 允許清單不分來源網域，適用於 WebView 載入的所有頁面。`ExternalLinks` 設為 `OpenInWebView` 時，外部頁面也套用同一份清單；預設的 `OpenInDefaultBrowser` 與 `Cancel` 不會把外部頁面載入 WebView。
- `LocalNetwork` 允許連線到區域網路的裝置與服務，`LoopbackNetwork` 允許連線到 `localhost`、`127.0.0.1` 與 `::1`，兩者互相獨立，也適用於 App 自己的頁面。WebView2 啟用區域網路存取檢查時才會要求這兩種權限，啟用後未允許的連線會失敗。檢查是否預設啟用由 WebView2 Runtime 決定，頁面會以 `fetch` 等方式連線到這些位址的 App 應事先加入對應的權限。Service Worker 與 Shared Worker 發出的連線不會觸發權限要求，`AllowedPermissions` 對它們不生效，App 須自行以 WebView2 的 `CoreWebView2Profile.SetPermissionStateAsync` 保存來源的權限。
- 頁面設有內容安全政策（CSP）時，`connect-src` 也要包含連線的位址。專案範本的 `index.html` 只允許 `'self'`。
- 決定不會寫入 WebView2 的使用者資料，修改 `AllowedPermissions` 後下次請求即生效。

### 啟動失敗處理

`StartupGuard` 包住啟動階段。啟動委派擲出例外或逾時時，記錄後顯示固定訊息，並以結束碼結束程式。啟動委派涵蓋建立服務容器、啟動 Generic Host 與建立主視窗。

```csharp
protected override async void OnStartup(StartupEventArgs e) {
    base.OnStartup(e);

    bool isStarted = await StartupGuard.RunAsync(
        this,
        async token => {
            serviceProvider = BuildServiceProvider();
            await host.StartAsync(token);
            new MainWindow(serviceProvider).Show();
        },
        new StartupGuardOptions { Timeout = TimeSpan.FromSeconds(30) },
        logger
    );
    if (!isStarted) {
        return;
    }
}
```

- 回傳 `false` 表示已顯示訊息並要求結束，呼叫端必須立即返回。
- 同步版本是 `StartupGuard.Run(application, startup, options, logger)`。同步委派無法被中斷，因此 `Run` 不套用逾時。
- `StartupGuardOptions` 的 `FailureTitle`、`FailureMessage`、`TimedOutMessage` 與 `ExitCode` 可覆寫，預設訊息依 UI 語系顯示繁體中文或英文，結束碼預設為 `1`。顯示的訊息不含例外細節，例外只寫入記錄。
- `Timeout` 預設為 `null`，不逾時。設定時必須大於零且不超過約 49.7 天，不合法時 `Run` 與 `RunAsync` 會同步擲出 `ArgumentOutOfRangeException`。設定時，傳給委派的 `CancellationToken` 會在逾時取消；委派不配合取消時，`RunAsync` 仍會在逾時返回，被放棄的委派繼續在背景執行。
- 與「[全域未處理例外](#全域未處理例外)」的分工如下。`StartupGuard` 只處理傳入的啟動委派內的例外，`GlobalExceptionHandler` 處理啟動完成之後的例外。記錄器在啟動前已可用時，先呼叫 `GlobalExceptionHandler.Attach` 再呼叫 `StartupGuard`；記錄器來自委派內才建立的服務容器時，在委派內於容器建立之後立即呼叫 `Attach`。
- 使用 `DesktopApp` 時，入口以 `StartupGuard` 包住自 `OnBeforeServices` 到視窗初次顯示的步驟（含建立與啟動 Generic Host、建立主視窗），啟動逾時與失敗訊息寫在 `DesktopAppOptions.StartupGuard`，`IsEnabled = false` 時委派直接執行、例外不攔截。守衛攔到的失敗與逾時寫入服務容器的記錄器；服務容器建立之前（`OnBeforeServices` 與容器建置本身）發生的失敗沒有記錄器可用，只顯示訊息並結束。

### 標題列深淺色

`TitleBarThemeController` 以 DWM 的深色標題列屬性切換視窗標題列，適用於使用系統標題列的視窗。

```csharp
// themeService 是 CloudyWing.DesktopKit.MudBlazor 的 ThemeService。
// System.Windows 也有 ThemeMode，檔案開頭以別名區分：using MudThemeMode = CloudyWing.DesktopKit.MudBlazor.ThemeMode;
TitleBarThemeController titleBar = new(this, loggerFactory.CreateLogger<TitleBarThemeController>());

void ApplyTitleBarTheme() {
    titleBar.Theme = themeService.Mode switch {
        MudThemeMode.Light => TitleBarTheme.Light,
        MudThemeMode.Dark => TitleBarTheme.Dark,
        _ => TitleBarTheme.System
    };
}

ApplyTitleBarTheme();
// Changed 可能在任何執行緒觸發，需要回到 UI 執行緒設定
themeService.Changed += () => Dispatcher.BeginInvoke(new Action(ApplyTitleBarTheme));
```

- `CloudyWing.DesktopKit.Wpf` 只提供 `TitleBarTheme`（`System`、`Light`、`Dark`），與主題服務的連動由 App 接線，如上例。
- `Theme` 預設為 `System`，讀取 Windows 的「應用程式模式」並在系統設定變更時即時跟隨；設為 `Light` 或 `Dark` 時不再跟隨。`IsDark` 回傳目前解析的結果。
- 視窗控制代碼尚未建立時，等到視窗的 `SourceInitialized` 之後才套用。視窗關閉或呼叫 `Dispose()` 後取消對系統設定的訂閱。
- Windows 11 組建 22000 起使用官方文件記載的 DWM 屬性。Windows 10 組建 17763 至 21999 先嘗試同一個屬性，失敗時退回未載於官方文件的舊屬性，屬盡力而為；設定失敗或較舊的系統不會變更標題列，也不會擲出例外，設定失敗只寫入記錄。
- 使用 `WindowChrome` 或自繪標題列的視窗不受影響。
- 使用 `DesktopApp` 時，容器可解析 `ThemeService` 的話，入口預設為主視窗建立 `TitleBarThemeController` 並跟隨主題模式。`DesktopAppOptions.MainWindow.TitleBarFollowsTheme = false` 關閉。

## 單一執行個體

`SingleInstanceCoordinator` 讓同一使用者在同一個 Windows 工作階段只有一個執行個體。第二個執行個體通知既有的執行個體後結束，既有視窗會被還原（含最小化與隱藏到系統匣）並置前。

```csharp
singleInstance = SingleInstanceCoordinator.Create(new SingleInstanceOptions {
    AppId = "MyApp",              // 只能包含英數字、點、連字號與底線
    DisplayName = "我的 App",     // 用於逾時提示，空白時使用 AppId
    ActivationArguments = e.Args  // 第二個執行個體要交給既有執行個體的命令列參數
});

if (singleInstance.Outcome == SingleInstanceOutcome.SignaledPrimary) {
    Shutdown(0);
    return;
}

if (singleInstance.Outcome == SingleInstanceOutcome.TimedOut) {
    MessageBox.Show(singleInstance.TimedOutMessage);
    Shutdown(1);
    return;
}

// 主視窗建立後訂閱啟用事件，先前累積的要求會在訂閱時補送
singleInstance.ActivationRequested += (_, args) => Dispatcher.BeginInvoke(new Action(() => {
    WindowActivation.Restore(MainWindow);
    // args.Arguments 是不受信任的輸入，使用前必須驗證
}));
```

| `Outcome` | 意義 | App 的處理 |
| --- | --- | --- |
| `Primary` | 目前的處理序是主要執行個體 | 繼續啟動 |
| `SignaledPrimary` | 已通知既有的執行個體 | 立即結束 |
| `TimedOut` | 既有的執行個體沒有在時間內回應 | 顯示 `TimedOutMessage` 後結束 |

- 識別名稱由 `AppId`、使用者與 Windows 工作階段組成，不同使用者或不同工作階段各自有一個執行個體。
- 事件處理常式在通知管道的背景執行緒呼叫，需要操作視窗時，用 `Dispatcher.BeginInvoke` 切回 UI 執行緒，不要同步等待 UI 執行緒（例如 `Dispatcher.Invoke`）。
- 處理常式在回覆第二個執行個體之前執行，必須只做轉送並立即返回。阻塞超過 `AttemptTimeout`（預設 1 秒）時，第二個執行個體會重送，同一組參數可能被收到兩次。
- 第一個訂閱者出現之前收到的啟用要求會排入佇列（最多 16 筆，相鄰且沒有參數的要求合併為一筆），訂閱時依序在執行訂閱的執行緒補送，通常是 UI 執行緒。任一訂閱者擲出例外只寫入記錄，不影響其他訂閱者。
- `WindowActivation.Restore` 還原隱藏與最小化的視窗並置前，可以在任何需要喚醒視窗的地方使用。
- 開機自動啟動帶 `--start-minimized`（見「[開機自動啟動、啟動時最小化與工作目錄](system-services.md#開機自動啟動啟動時最小化與工作目錄)」）時，既有的執行個體收到的參數也含它。是否還原視窗由 App 的處理常式決定，以 `StartMinimized.IsRequested(args.Arguments)` 判定，為 `true` 時不呼叫 `WindowActivation.Restore`，套件不會自動略過還原。

  ```csharp
  singleInstance.ActivationRequested += (_, args) => Dispatcher.BeginInvoke(new Action(() => {
      if (!StartMinimized.IsRequested(args.Arguments)) {
          WindowActivation.Restore(MainWindow);
      }
  }));
  ```

- 不需要參數的 App 可以繼續使用 `SetActivationHandler(Action)`，重複呼叫時取代前一次設定，與 `ActivationRequested` 可以同時使用。
- 啟動參數的上限為 32 個、UTF-8 位元組總和 8192 個。超過時只在參數邊界截斷，不會切斷單一參數；遇到第一個會使個數或位元組總和超過上限的參數時，該參數與其後的參數都不傳遞；截斷時第二個執行個體寫入記錄，`ActivationRequestedEventArgs.IsTruncated` 為 `true`。使用 `DesktopApp` 時第二個執行個體的記錄不會輸出，截斷由主要執行個體記錄，只含保留的參數個數，原始個數只有第二個執行個體知道。記錄只含參數個數，不含內容。
- `Arguments` 不含執行檔路徑，也不傳遞第二個執行個體的工作目錄，相對路徑會在既有執行個體以它的工作目錄解析。建議傳遞前先轉成絕對路徑。
- 參數是同一使用者的其他處理序也可以送出的輸入，套件不會執行或解讀參數，App 使用前必須驗證，例如只接受已知的旗標與路由。
- 因繪圖執行緒失效而換新程序時，新程序先等失效程序結束才協商，不會被當成第二個執行個體而結束，見「[繪圖執行緒失效後換新程序](#繪圖執行緒失效後換新程序)」。
- 通知管道建立失敗時只寫入記錄，App 照常執行，但無法被第二個執行個體喚醒。
- `Create` 與 `Dispose` 必須在同一個執行緒呼叫，例如 `OnStartup` 與 `OnExit` 所在的 UI 執行緒。
- `NegotiationTimeout`（預設 5 秒）、`AttemptTimeout`（預設 1 秒）與 `RetryInterval`（預設 250 毫秒）可由 `SingleInstanceOptions` 調整。三者必須大於零，`NegotiationTimeout` 與 `AttemptTimeout` 上限約 49.7 天，`RetryInterval` 上限約 24.8 天，不合法時 `SingleInstanceCoordinator.Create` 會擲出 `ArgumentOutOfRangeException`。
- 使用 `DesktopApp` 時，入口依 `AppId` 與 `DisplayName` 協商，結果為 `SignaledPrimary` 時結束程式（結束碼 0），`TimedOut` 時顯示 `TimedOutMessage` 並以結束碼 1 結束；為主要執行個體時，入口訂閱啟用要求，在 UI 執行緒還原視窗後觸發 `DesktopApp.ActivationRequested`。要求的參數依 `DesktopAppOptions.InitialPresentation.Configure` 設定的最小化參數名稱（預設 `--start-minimized`）以 `StartMinimized.IsRequested` 判定，為 `true` 的要求不還原視窗，仍觸發事件；`InitialPresentation` 停用或取代時同樣採用該設定的名稱。選項寫在 `DesktopAppOptions.SingleInstance`，`IsEnabled = false` 時略過協商與訂閱。協商早於服務容器建立，主要執行個體在這段期間的記錄先暫存，容器建立後補送到 App 的記錄器；第二個執行個體不建立服務容器，它的記錄不會輸出。

Mutex 與通知管道的名稱格式可由 `MutexNameFormat` 與 `PipeNameFormat` 覆寫，`null` 時使用預設格式。

| 選項 | 預設格式 |
| --- | --- |
| `MutexNameFormat` | `Local\CloudyWing.DesktopKit.{AppId}-{Sid}` |
| `PipeNameFormat` | `CloudyWing.DesktopKit.{AppId}-{Sid}-{SessionId}` |

- 可用的佔位符只有 `{AppId}`、`{Sid}`（使用者的 SID）與 `{SessionId}`（Windows 工作階段編號），區分大小寫，使用其他大括號內容擲出 `ArgumentException`。
- Mutex 名稱含反斜線時，只能以 `Local\` 或 `Global\` 開頭，長度不可超過 259 個字元；管道名稱不可含反斜線或斜線、不可為 `anonymous`，且加上 Windows 前綴 `\\.\pipe\` 後的完整路徑不可超過 256 個字元，名稱本身最多 247 個字元。
- 格式不含 `{Sid}` 時，名稱在整台機器共用，其他使用者的第二個執行個體連不上管道，會顯示逾時。格式不含 `{SessionId}` 時，同一使用者在不同工作階段的管道可能互相衝突。
- `AppId` 仍必須設定，通知的命令字串含 `AppId`，命令字串不可覆寫。

## WebView 重建與路由還原

WebView2 在工作階段解鎖、系統睡眠喚醒、顯示設定變更或處理序失敗之後，畫面可能變成空白。`BlazorWebViewHost` 會在這些情況重建 WebView，並還原到重建前的路由（含 query）。取不到路由時，重建後停在首頁。顯示設定變更會先判斷是否需要重建，螢幕配置沒變且畫面可呈現時不重建，頁面不重新載入；工作階段解鎖與系統睡眠喚醒仍會重建。

觸發來源由 `WebViewHostOptions.Recovery.Triggers` 設定，沒有勾選的來源不會觸發重建。

| `RecoveryTriggers` | 來源 | 預設 |
| --- | --- | --- |
| `SessionUnlock` | 工作階段解除鎖定 | 啟用 |
| `PowerResume` | 系統從睡眠或休眠恢復 | 啟用 |
| `DisplaySettingsChanged` | 顯示設定變更（需要時才重建，條件見下方清單） | 啟用 |
| `RenderProcessFailed` | WebView2 的 render 處理序結束或沒有回應 | 啟用 |
| `BrowserProcessExited` | WebView2 的 browser 處理序結束 | 啟用 |
| `GraphicsException` | 已知的 WebView2 圖形例外（見「[全域未處理例外](#全域未處理例外)」） | 啟用 |
| `SessionRemoteConnect` | 遠端桌面連線至工作階段 | 停用 |
| `SessionConsoleConnect` | 主控台重新連線至工作階段 | 停用 |
| `WindowRestoredFromHidden` | 視窗由隱藏狀態還原（`IsVisible` 由 `false` 變為 `true`） | 停用 |

```csharp
options.Recovery.Triggers = RecoveryTriggers.Default | RecoveryTriggers.SessionRemoteConnect | RecoveryTriggers.WindowRestoredFromHidden;
options.Recovery.BusyCoordinator = busyCoordinator;     // 協調器忙碌時延後重建，見「[忙碌狀態協調](busy-and-operations.md#忙碌狀態協調)」
options.Recovery.IsBusy = () => operations.HasRunning;   // 協調器以外的忙碌條件，兩者任一為忙碌就延後
```

- 連續觸發會合併為一次重建。每次觸發都重新計時，`DebounceDelay` 預設為 3 秒。`DebounceDelay`、`BusyRecheckDelay` 與 `ReleaseTimeout` 必須大於零且不超過約 49.7 天，不合法時建構 `BlazorWebViewHost` 會擲出 `ArgumentOutOfRangeException`。
- 待處理的觸發只有 `DisplaySettingsChanged` 時，到期後依下列順序判斷是否重建。含其他來源時（包括 `RequestRebuild`）照一般流程重建。忙碌與最小化的延後先於這項判斷。
  - 讀不到目前的螢幕配置，或讀不到建立 WebView 時的配置，就重建。配置指全部螢幕的邊界與 DPI，不含裝置名稱與工作區。
  - 配置相同、WebView 控制項可見且畫面緩衝區可用時不重建；`IsFrameRecoveryEnabled` 啟用時另外檢查是否需要補畫。
  - 判斷時擲出例外就重建。
  - 其餘情況包括配置與建立 WebView 時不同、緩衝區不可用或讀不到，以及控制項不可見。到最後一次觸發後 10 秒會再判斷一次，仍屬這些情況才重建；`DebounceDelay` 超過 10 秒時以它為準。因此視窗隱藏時收到顯示設定變更仍會重建，畫面失效的視窗在重建前會保持空白，喚醒時螢幕分批恢復的話，空白時間從最後一次觸發起再加 10 秒。
- `BusyCoordinator` 或 `IsBusy` 任一為忙碌時延後重建，每隔 `BusyRecheckDelay`（預設 3 秒）再檢查一次，因此協調器變為閒置後，重建最多再延遲一個 `BusyRecheckDelay`。兩者都在每次判斷時讀取，任一來源擲出例外時視為不忙碌，並寫入記錄。
- `WindowRestoredFromHidden` 涵蓋所有讓視窗再次顯示的來源，例如系統匣、單一執行個體喚醒與直接呼叫 `Show()`。此來源略過 `DebounceDelay`，視窗還原後立即排程重建，先前累積的其他原因併入同一次重建，仍受忙碌延後約束。重建進行中收到的還原只合併原因，規則同下方 `RequestRebuild(reason, skipDelay: true)`。第一次顯示與最小化後還原都不重建。
- `RequestRebuild(reason)` 由 App 自訂的來源觸發重建，不受 `Triggers` 過濾，仍會經過 `DebounceDelay` 的合併與忙碌延後。
- `RequestRebuild(reason, skipDelay: true)` 略過防抖，到期時間為現在，仍受忙碌延後與關閉流程延後約束。重建進行中收到的要求只合併原因，重建之後仍以防抖排程。
- `NavigateToAsync(route)` 導覽到 App 內的路由，可由任何執行緒呼叫，不會顯示視窗；視窗隱藏時先呼叫 `WindowActivation.Restore`。`route` 為相對路由，例如 `claude`、`/claude`、`claude?tab=1`，前後空白會先去除，反斜線視同斜線；空白、含 `://`、以 `//` 或反斜線開頭（含 `/` 與反斜線混用）、含控制字元或第一段含冒號的路由擲出 `ArgumentException`。`Start()` 之前呼叫擲出 `InvalidOperationException`。
- `NavigateToAsync` 已導覽回傳 `true`；派送重試超過 10 秒、派送失敗、宿主已釋放或視窗已關閉回傳 `false`。導覽與重建同時發生時，導覽結果可能遺失，回傳值仍為 `true`。
- 重建的順序為擷取路由、建立新控制項、隱藏舊控制項，之後舊控制項的釋放與路由還原並行進行，路由還原不等舊控制項釋放完成，因此新控制項不會停在首頁等待。單次導覽派送逾時時，路由還原會隔一段時間重試，直到導覽成功或到達期限；派送擲出例外時停止還原並寫入記錄。兩種情況都不視為已還原。
- 舊控制項在 `ReleaseTimeout`（預設 5 秒）內沒有完成 `DisposeAsync` 時會強制釋放，此時舊控制項範圍內的 scoped 服務不會被 Dispose（已知限制）。
- `WindowCloseController` 的關閉流程進行中，同一個視窗上的宿主會延後重建，不需要 App 另外設定 `IsBusy`。
- 視窗最小化期間到期的重建同樣延後，每隔 `BusyRecheckDelay` 再檢查一次，視窗離開最小化之後才重建（WebView2 無法在最小化的視窗中初始化繪圖）。視窗第一次顯示就是最小化，或呼叫 `Start()` 時視窗已最小化的情況另見「[開機自動啟動、啟動時最小化與工作目錄](system-services.md#開機自動啟動啟動時最小化與工作目錄)」。
- 重建時，等待中的確認對話框（見「[確認對話框與 Snackbar](prompts-and-errors.md#確認對話框與-snackbar)」）會回傳 `false`，不會一直等待。
- 重建後元件重新建立，元件內的狀態重設，singleton 服務的狀態保留。
- 單次重建失敗只寫入記錄，不會讓程式結束，之後的觸發仍可重建。視窗已關閉時不重建。
- 記錄一律交給 `ILogger`，套件不寫自己的記錄檔。重建相關的時間設定在建構 `BlazorWebViewHost` 時讀取。

重建期間，套件由背景執行緒監看 UI 執行緒，並記錄下列事件。同一次重建的記錄帶有相同的重建識別碼。步驟記錄的等級是 `Debug`，需要時把 `CloudyWing.DesktopKit.Wpf` 分類的記錄等級調為 `Debug`。

| EventId | 等級 | 內容 |
| --- | --- | --- |
| 4121 | Debug | 開始某個重建步驟 |
| 4122 | Debug | 結束某個重建步驟與耗時。步驟因例外離開時同樣記錄，不代表步驟成功 |
| 4123 | Error | UI 執行緒約 10 秒沒有回應，含最後觀測到的步驟、已等待時間、螢幕數量與緩衝區狀態 |
| 4124 | Warning | 監看本身失敗，已停止監看 |

- 4123 只記錄，不中斷重建，同一次重建至多一筆。其中的步驟是最後觀測到的步驟，不一定是造成停止回應的原因。
- 步驟為 `ReadEnvironment` 時，UI 執行緒正在讀取螢幕數量與緩衝區狀態，記錄中的這兩項是上一次讀到的值，尚未讀到時為「未知」。這個步驟沒有 4121 與 4122 記錄。
- UI 執行緒開始關閉後不寫出 4123。
- UI 執行緒停止回應時，可擷取傾印檔分析。在工作管理員對該程序選擇建立傾印檔，或執行 `dotnet-dump collect --process-id <pid> --type Full`（見 [dotnet-dump 說明](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-dump)）。`dotnet-dump` 不能顯示原生堆疊框架，分析時改用 WinDbg 或 Visual Studio。
- 傾印檔含程序記憶體，可能有敏感資料，提供給他人前先確認內容。
- 使用 `DesktopApp` 時，UI 執行緒停止回應達 `UnresponsiveTimeout`（預設 60 秒）後會換新程序，見「[繪圖執行緒失效後換新程序](#繪圖執行緒失效後換新程序)」，傾印檔須在此之前擷取。重現問題時可調長 `UnresponsiveTimeout`；設為約 12 秒以下時，程序可能在 4123 寫出前就結束。

## 畫面停在舊內容時的自動補畫

`WebView2CompositionControl` 偶爾會丟棄收到的影格。頁面之後沒有變化時不再有新的影格，畫面停在舊內容，例如啟動時的載入文字。`BlazorWebViewHost` 偵測到最新的影格沒有呈現時，要求 WebView2 重新產生一個影格。

此功能預設啟用，App 不需要任何操作。要關閉時設定 `WebViewHostOptions.IsFrameRecoveryEnabled`，使用 `DesktopApp` 的 App 在 `MainWindow.ConfigureWebView` 設定。

```csharp
options.IsFrameRecoveryEnabled = false;
```

- 補畫不重建 WebView、不執行指令碼，也不修改頁面，元件狀態、捲動位置與焦點不受影響。
- 確認最新的影格已呈現後不再補畫，畫面靜止時沒有計時器與輪詢。無法確認時（例如鎖定畫面後恢復）會補畫一次，畫面內容不變。
- 此功能讀取 WebView2 控制項的內部狀態。使用的 WebView2 版本不支援時自動停用，寫入一次警告（EventId 4926，含控制項版本），畫面停在舊內容的情況可能再出現。
- 重試 8 次仍無法確認畫面為最新內容時寫入警告（EventId 4922，每個 WebView 只寫一次），等下一個影格或視窗狀態改變再檢查。連續 3 輪補畫都沒有成功時，停用該 WebView 的補畫（EventId 4923）。檢查擲出例外時同樣停用（EventId 4924）。WebView 重建後重新啟用。
- 只涵蓋整個影格被丟棄的情況。影格已呈現但內容不完整時不會補畫。
- 只適用於 `BlazorWebViewHost` 建立的 WebView。

## 系統匣與關閉流程

`TrayIconService` 提供系統匣圖示，`WindowCloseController` 決定按下視窗關閉鈕時的行為。兩者各自獨立，App 可以只使用其中一個。

```csharp
TrayIconService tray = new(
    new TrayIconOptions { ToolTip = "我的 App" },
    loggerFactory.CreateLogger<TrayIconService>()
);
WindowCloseController closeController = new(
    this,
    new WindowCloseOptions {
        BehaviorProvider = () => settings.MinimizeToTray ? CloseBehavior.MinimizeToTray : CloseBehavior.Exit,
        // 停止接受新作業、等待進行中的作業、停止背景服務，backgroundWorker 是 App 自己的服務
        ShutdownAsync = token => backgroundWorker.StopAsync(token),
        ShutdownTimeout = TimeSpan.FromSeconds(30)
    },
    tray,
    loggerFactory.CreateLogger<WindowCloseController>()
);
tray.OpenRequested += (_, _) => WindowActivation.Restore(this);
tray.ExitRequested += (_, _) => closeController.RequestExit();
```

系統匣圖示：

- 選單依序為「開啟」、App 的自訂項目與「結束」，由 Windows 依預設樣式繪製，不提供深色模式。「開啟」固定在最上方、「結束」固定在最下方，不能隱藏或移動，文字可由 `OpenText` 與 `ExitText` 覆寫。兩者預設為 `null`，每次開啟選單時顯示目前 UI 語系的內建文字，語言切換後的下一次開啟即為新語言；指定字串後一律顯示該字串，不隨語言切換。雙擊圖示等同「開啟」。
- 自訂項目加入 `TrayIconOptions.MenuItems`，依加入順序顯示在「開啟」與「結束」之間。選單不會自動插入分隔線，需要時自行加入 `TrayMenuSeparator`，例如放在清單首尾，把自訂項目與「開啟」「結束」隔開。`MenuItems` 不可含 `null`，否則建構 `TrayIconService` 時擲出 `ArgumentException`。
- `TrayMenuItem` 的 `Text` 不可為空白，`&` 標示存取鍵，`&&` 顯示為一個 `&`。`IsEnabled` 控制可否點選，`IsChecked` 控制勾選狀態。使用者選擇項目時，選單關閉後在 UI 執行緒觸發 `Click`。
- `TrayMenuItem` 以第二個建構式帶入子項目即成為子選單，只支援一層，子項目不可再帶子選單，違反時擲出 `ArgumentException`。帶子選單的項目點選只展開子選單，不觸發 `Click`；`IsEnabled` 為 `false` 時子選單無法展開。
- `MenuOpening` 在每次開啟選單前於 UI 執行緒同步執行，執行完畢後才建立選單，所以在其中更新的 `Text`、`IsEnabled`、`IsChecked` 與 `IsVisible` 於該次開啟即呈現，執行中切換語言後也在這裡重設自訂項目的文字。`MenuOpening` 擲出的例外不會被攔截，該次選單不會開啟。
- 一般項目、帶子選單的項目、分隔線與子選單內的項目都能以 `IsVisible` 隱藏，預設顯示。隱藏項目不影響其他項目的點選。沒有隱藏任何項目時，分隔線照 `MenuItems` 的內容顯示。
- 分隔線依所在位置判定。位置指兩個顯示中的項目之間，或選單頭尾與最近的顯示項目之間。同一位置有以 `IsVisible` 隱藏的內容時，分隔線合併為最多一條，原本就相鄰的分隔線也一併合併。主選單保留「開啟」之後與「結束」之前的分隔線，自訂項目全部隱藏時兩者之間最多剩一條；子選單去掉因隱藏而落在頭尾的分隔線。
- 子選單有子項目以 `IsVisible` 隱藏，且沒有任何顯示中的項目時，整個子選單不顯示。
- 建構 `TrayIconService` 之後，選單的項目結構固定，對 `MenuItems` 的增刪不影響選單。數量會變動的項目（例如最近開啟的檔案），先建立固定數量的 `TrayMenuItem`，在 `MenuOpening` 設定文字並隱藏用不到的項目。項目的 `Text`、`IsEnabled`、`IsChecked` 與 `IsVisible` 沒有鎖，請在 UI 執行緒修改，例如在 `MenuOpening` 或 `Click` 中；修改於下一次開啟選單時呈現。同一個 `TrayMenuItem` 可出現在多個位置，各位置共用同一份狀態與 `Click`。
- 以鍵盤叫出選單（Win+B 聚焦系統匣後按 Shift+F10 或選單鍵）時，選單出現在游標位置。選單無法顯示時，不擲出例外，只寫入記錄，下一次叫出選單會重新嘗試。
- 圖示由 `IconUri`（WPF 資源的 pack URI）指定，未指定時使用系統預設的應用程式圖示。`ToolTip` 必須設定。
- 執行中以 `TrayIconService.SetToolTip` 更換提示文字。圖示已建立時立即更新且不重新建立圖示，尚未建立時於第一次 `TryShow()` 使用新文字。可從任何執行緒呼叫。空白文字擲出 `ArgumentException`；服務釋放後以有效文字呼叫沒有作用。套用失敗時不擲出例外，只寫入記錄，下一次呼叫 `SetToolTip` 或 `TryShow()` 時重試。
- 提示文字超過 127 個字元（UTF-16）時截短，不拆開代理配對字元，建構時指定的 `ToolTip` 同樣適用。
- 圖示延遲到呼叫 `TryShow()` 才建立。建立或顯示失敗時回傳 `false` 並寫入記錄，不擲出例外，下次呼叫會重試。`Hide()` 隱藏圖示但不釋放。
- `TryShowBalloon` 顯示氣泡通知，`StatusKind` 對應氣泡圖示。圖示尚未顯示時回傳 `false`，點擊氣泡會觸發 `BalloonClicked`。
- `TryShowBalloon(title, message, kind, data)` 顯示帶識別資料的氣泡，點擊時 `BalloonActivated` 的 `Data` 交還該資料，`IsTagged` 為 `true`。系統匣同時只有一則氣泡，資料歸屬於最近一則成功顯示的氣泡，後一則取代前一則（不論前一則是否帶資料）；顯示失敗時前一則的資料維持原樣。點擊後資料清空，氣泡逾時或被關閉不會清空，圖示隱藏或釋放時一併清空。以不帶資料的多載顯示的氣泡，點擊時 `IsTagged` 為 `false`、`Data` 為 `null`。`BalloonClicked` 與 `BalloonActivated` 並存，點擊時先觸發 `BalloonClicked`，再觸發 `BalloonActivated`。需要不依賴系統匣的通知介面時，見「[通知](prompts-and-errors.md#通知)」。
- 建構 `TrayIconService` 之前必須已建立 `Application`。
- 何時顯示或隱藏圖示由 App 決定，例如依使用者設定呼叫 `TryShow()` 與 `Hide()`。
- UI 執行緒停止後，由其他執行緒呼叫 `TrayIconService` 的成員不擲出例外（空白的提示文字除外）。`TryShow()` 與 `TryShowBalloon` 回傳 `false`，以有效文字呼叫 `SetToolTip` 與呼叫 `Hide()` 沒有作用。`IsVisible` 維持最後的狀態，呼叫 `Dispose()` 之後為 `false`。此時圖示不由套件移除，程序結束後可能殘留到滑鼠移過。
- 公開 API 不暴露 WinForms 型別，引用端不需要啟用 `UseWindowsForms`。

加入自訂項目、分隔線與子選單的寫法如下。

```csharp
TrayMenuItem autoRun = new("開機時啟動");
autoRun.Click += (_, _) => settings.AutoRun = !settings.AutoRun;

TrayMenuItem traditionalChinese = new("繁體中文");
TrayMenuItem english = new("English");
TrayMenuItem language = new("語言", [traditionalChinese, english]);

TrayIconOptions options = new() {
    ToolTip = "我的 App",
    // 選單開啟前同步執行，在這裡更新項目，該次開啟的選單即呈現
    MenuOpening = () => autoRun.IsChecked = settings.AutoRun
};
options.MenuItems.Add(autoRun);
options.MenuItems.Add(new TrayMenuSeparator());
options.MenuItems.Add(language);
```

關閉流程：

- `CloseBehavior` 有 `Exit`（結束程式）與 `MinimizeToTray`（隱藏視窗並縮到系統匣）。可以用 `Behavior` 固定，或用 `BehaviorProvider` 在每次關閉時依使用者設定決定。`BehaviorProvider` 擲出例外時視為 `Exit`。
- 行為為 `MinimizeToTray`，但沒有傳入系統匣或圖示無法顯示時，視窗保持開啟並提示 `TrayUnavailableMessage`（預設為 `null`，顯示當下使用目前 UI 語系的內建文字，指定字串後不隨語言切換）。
- 真正結束前會執行 `ShutdownAsync`，逾時（`ShutdownTimeout`，預設 30 秒）時取消傳入的 `CancellationToken`。作業完成後視窗才關閉。`ShutdownTimeout` 必須大於零，不合法時建構 `WindowCloseController` 會擲出 `ArgumentOutOfRangeException`；不檢查上限，超過約 49.7 天時，關閉時會以失敗提示（`ShutdownFailedMessage`）呈現並還原視窗。
- 作業逾時或失敗時，視窗重新顯示並提示 `ShutdownTimedOutMessage` 或 `ShutdownFailedMessage`（預設為 `null`，顯示當下使用目前 UI 語系的內建文字，指定字串後不隨語言切換），使用者可以再試一次關閉。只有 `ShutdownTimeout` 到期才顯示逾時提示；`ShutdownAsync` 在到期前自行擲出的例外（含 `OperationCanceledException` 與 `TimeoutException`）顯示失敗提示。作業進行中收到的重複關閉要求會被忽略。
- 逾時、失敗與系統匣圖示無法顯示三種提示框都帶警告圖示，標題共用 `NoticeTitle`。`NoticeTitle` 預設為 `null`，提示框沒有標題；指定空白字串時建構 `WindowCloseController` 會擲出 `ArgumentException`。
- 作業不配合取消時，逾時後視窗仍會還原，但該次作業可能仍在背景執行。使用者再次關閉視窗時會再呼叫一次 `ShutdownAsync`，兩次作業可能同時進行，因此作業必須可重入，或自行以旗標略過重複進入。
- 設定 `BusyCoordinator`（見「[忙碌狀態協調](busy-and-operations.md#忙碌狀態協調)」）後，關閉前先停止接受新作業並等待進行中的作業結束，再執行 `ShutdownAsync`（若有設定）。停止接受、等待與 `ShutdownAsync` 共用同一個 `ShutdownTimeout`。逾時或失敗時先恢復接受新作業，再還原視窗。
- `CancelActiveOperationsOnClose` 預設為 `true`，停止接受時取消進行中作業租約的權杖；設為 `false` 時只等待作業自然結束。關閉失敗後，已被取消的租約不會還原，由 App 決定是否重新啟動作業。
- `ShutdownAsync` 內不可再登記新作業，因為已停止接受；獨佔租約（例如更新套用中）不會被等待。
- `RequestExit()` 略過 `MinimizeToTray`，直接走結束流程，供系統匣的「結束」使用。
- `IsExitInProgress` 在已呼叫 `RequestExit()`，或關閉流程進行中、視窗已放行關閉時為 `true`，可由任何執行緒讀取。關閉作業逾時或失敗而還原視窗後恢復為 `false`。繪圖執行緒失效時，套件以它判定使用者是否正在結束程式，見「[繪圖執行緒失效後換新程序](#繪圖執行緒失效後換新程序)」。
- `ShutdownAsync` 在視窗關閉之前執行。更新的「關閉時套用」（見「[關閉時套用](updates.md#關閉時套用)」）在 `OnExit` 釋放服務容器之後呼叫，因此順序為 `ShutdownAsync`、視窗關閉、`OnExit` 釋放服務容器、`ApplyOnExitAsync`。
- 使用 `DesktopApp` 時，入口依 `MainWindow.Tray` 與 `MainWindow.CloseController` 建立系統匣與關閉流程，`BehaviorProvider`、`ShutdownAsync` 等在 `CloseController.Configure` 設定，系統匣的選單項目與 `MenuOpening` 在 `Tray.Configure` 設定（`Configure` 執行時 `app.Tray` 尚為 `null`，`MenuOpening` 與 `Click` 的處理常式改用 `app` 或已解析的服務），`BusyCoordinator` 預設為服務容器的 `IBusyCoordinator`，`NoticeTitle` 預設為 `DesktopAppOptions.DisplayName`（空白時為 `AppId`），可在 `Configure` 改成其他值或 `null`。`Tray` 與 `CloseController` 各自可用 `IsEnabled = false` 關閉。視窗關閉後，`OnExit` 先停止繪圖失效監看，再依序停止 Generic Host（`IHostedService` 與 `BackgroundService` 於此停止，等待至多 `HostOptions.ShutdownTimeout`，預設 5 秒）、釋放全域未處理例外攔截器、呼叫 `OnExiting`、釋放視窗資源與服務容器、釋放單一執行個體，最後套用更新，因此背景服務在容器釋放之前停止。每一步的例外只記錄，不中斷後續步驟。

Windows 登出或關機：

- 預設不等待。WPF 在 `Application.SessionEnding` 之後直接結束程式，取消 `Window.Closing` 沒有作用。行為為 `Exit` 時，停止接受新作業與 `ShutdownAsync` 可能啟動了卻來不及完成；行為為 `MinimizeToTray` 時不會啟動。
- 需要等待時，設定 `SessionEndingShutdownTimeout`。預設為 `null`；有值時必須大於零，不合法時建構 `WindowCloseController` 會擲出 `ArgumentOutOfRangeException`，超過約 49.7 天時以該上限計。是否訂閱事件在建構 `WindowCloseController` 時決定。

  ```csharp
  new WindowCloseOptions {
      BusyCoordinator = coordinator,
      ShutdownAsync = token => backgroundWorker.StopAsync(token),
      SessionEndingShutdownTimeout = TimeSpan.FromSeconds(4)
  }
  ```

- 設定後，登出或關機時不論 `Behavior` 與 `BehaviorProvider` 為何，都在事件返回前依序停止接受新作業、等待進行中的作業、執行 `ShutdownAsync`，三者共用這個時限（`ShutdownTimeout` 不用於這段）。等待期間 UI 執行緒繼續處理訊息，作業可以回 UI 執行緒續行。`ShutdownAsync` 同步執行的部分會阻塞 UI 執行緒，時限無法中斷它；等待期間開啟的強制回應對話框（例如 `MessageBox`）也會讓等待延長到對話框關閉。多個視窗各自設定時限時，等待時間會相加。等待期間在 UI 執行緒同步呼叫其他程序的 COM 元件會失敗（`0x8001010D`），需要時改在背景執行緒呼叫。
- 使用者已按下關閉、流程仍在進行中時，等待同一個流程，不重複執行 `ShutdownAsync`。
- 逾時或失敗只寫入記錄，不顯示提示、不還原視窗、不恢復接受新作業，工作階段照常結束。
- 在套件之前訂閱的 `SessionEnding` 處理常式已把 `Cancel` 設為 `true` 時，套件不做任何事。之後的處理常式取消工作階段結束時，套件恢復接受新作業，之後可以照常關閉；已執行過的 `ShutdownAsync` 不會復原，下次關閉會再執行一次。使用者在這之前已按下關閉，且流程仍在進行或已完成時，改為接續原本的關閉；等待期間才按下的關閉，會在恢復後重新執行。
- Microsoft 的[關機行為說明](https://learn.microsoft.com/windows/win32/shutdown/shutdown-changes-for-windows-vista)指出，App 約有 5 秒回應關機要求，超過後系統顯示阻擋關機的畫面，沒有可見視窗的程式（例如縮到系統匣）會直接被終止。建議時限設在 5 秒以內。
- 這段等待不含視窗關閉之後的 `OnExit` 步驟（停止 Generic Host 等），系統可能在這些步驟完成前終止程式。重要資料仍應隨時儲存。

讓使用者在設定頁選擇關閉行為時，使用 `CloseBehaviorSettingsSection<TValue>`。區塊只顯示選項並回報選擇，儲存由 App 負責；App 把選擇存進自己的設定，`WindowCloseOptions.BehaviorProvider` 在每次關閉時讀取同一份設定，兩者即可連動。

```razor
@using CloudyWing.DesktopKit.Wpf

<CloseBehaviorSettingsSection TValue="CloseBehavior"
                              Options="@closeOptions"
                              Value="@settings.CloseBehavior"
                              ValueChanged="@OnCloseBehaviorChanged"
                              Saving="@saving"
                              ErrorText="@errorText" />

@code {
    private static readonly IReadOnlyList<SettingOption<CloseBehavior>> closeOptions = [
        new() { Value = CloseBehavior.Exit, Text = "結束程式" },
        new() { Value = CloseBehavior.MinimizeToTray, Text = "縮到系統匣，程式繼續執行" }
    ];
}
```

`Options` 必填，`Title`、`Description` 與 `Legend` 可覆寫區塊文字，`Disabled` 為 `true` 或 `Saving` 為 `true` 時整組選項停用，`ErrorText` 有值時顯示在區塊底部。

## 全域未處理例外

`GlobalExceptionHandler.Attach` 攔截 UI 執行緒（`Dispatcher`）、`AppDomain` 與未被觀察的 `Task` 例外，交給 `ILogger` 記錄。

建議在 `OnStartup` 建立服務容器之後、建立主視窗之前呼叫 `Attach`，主視窗與宿主啟動時發生的例外也會被攔截。宿主在主視窗建立之後，再用 `SetHost` 交給它判定圖形例外。與 `StartupGuard` 的分工與呼叫順序見「[啟動失敗處理](#啟動失敗處理)」。

```csharp
// logger 是 ILogger，例如 loggerFactory.CreateLogger<App>()
exceptionHandler = GlobalExceptionHandler.Attach(
    this,
    logger,
    new GlobalExceptionOptions {
        UiExceptionHandler = exception => UiExceptionAction.ShowErrorAndExit
    }
);

mainWindow = new MainWindow(serviceProvider);
exceptionHandler.SetHost(mainWindow.Host);   // MainWindow.Host 是主視窗內建立的 BlazorWebViewHost
```

| 來源 | 處置 | 記錄等級 |
| --- | --- | --- |
| UI 執行緒例外，且判定為 WPF 繪圖執行緒失效 | 設定 `RenderFailureHandler` 時呼叫它並標記為已處理，不顯示錯誤提示，也不經 WebView2 圖形例外判定與 `UiExceptionHandler`；未設定時依下列各列處置 | Warning |
| UI 執行緒例外，且為已知的 WebView2 圖形例外 | 標記為已處理並重建 WebView（需要設定宿主） | Warning |
| UI 執行緒的其他例外 | 預設顯示錯誤提示後結束程式，可由 `UiExceptionHandler` 覆寫 | Error |
| `AppDomain` 的未處理例外 | 執行階段即將終止，無法取消，只記錄 | Critical |
| 未被觀察的 `Task` 例外 | 標記為已觀察，繼續執行 | Warning |

- UI 執行緒例外依序判定為結束流程已開始、繪圖執行緒失效、WebView2 圖形例外，其餘交給 `UiExceptionHandler`。繪圖執行緒失效的判定依據見「[繪圖執行緒失效後換新程序](#繪圖執行緒失效後換新程序)」。
- `RenderFailureHandler` 在 UI 執行緒呼叫，必須立即返回；擲出例外時寫入記錄並改走其餘處置。結束流程已開始後不呼叫。
- `UiExceptionHandler` 回傳 `UiExceptionAction`。`ShowErrorAndExit` 為預設處置，`Ignore` 記錄後繼續執行，`LeaveUnhandled` 記錄後交給 WPF 的預設行為，程式會終止。委派擲出例外時視同 `ShowErrorAndExit`。
- 錯誤提示的標題、內文與結束碼由 `ErrorTitle`、`ErrorMessage` 與 `ExitCode` 設定。`ErrorTitle` 與 `ErrorMessage` 預設為 `null`，顯示當下使用目前 UI 語系的內建文字，指定字串後不隨語言切換；預設結束碼為 `1`。提示不包含例外的細節。結束流程開始後，後續的 UI 例外只記錄並標記為已處理，不再提示，也不會呼叫 `UiExceptionHandler`。
- 設定宿主（`Attach` 的 `host` 參數或 `SetHost`）後，已知的 WebView2 圖形例外由 `host.TryHandleUnhandledException` 判定，`Triggers` 含 `GraphicsException` 才會重建。短時間內反覆發生時不再吞下，改走一般處置。沒有設定宿主時，WebView2 圖形例外改走一般處置；繪圖執行緒失效的判定不需要宿主。
- 例外物件連同訊息文字交給記錄器，是否過濾由 App 的 logging provider 決定。
- `Dispose` 取消三個事件的訂閱。
- 使用 `DesktopApp` 時，入口在建立 Generic Host 之後、啟動它之前呼叫 `Attach`，主視窗建立後呼叫 `SetHost`，關閉時釋放；`RenderFailureHandler` 預設為要求換新程序，`ExceptionHandler.Configure` 可包裝或清除。選項寫在 `DesktopAppOptions.ExceptionHandler`，`IsEnabled = false` 時不攔截，也不呼叫 `SetHost`。

## 繪圖執行緒失效後換新程序

WPF 的繪圖執行緒失效後，同一個程序內無法恢復繪圖，畫面停止更新或整個視窗停止回應。使用 `DesktopApp` 時，入口偵測到失效會以新程序重新啟動 App，並結束失效的程序，這個過程稱為換手。功能預設啟用，不需要任何設定。

失效有兩種偵測來源，對應 `RenderFailureTrigger` 的兩個值。

| 來源 | `RenderFailureTrigger` | 判定 |
| --- | --- | --- |
| 例外 | `Exception` | UI 執行緒收到 HResult 為 `0x88980406` 的 `COMException`，或擲出位置為 WPF 合成分區失效通知的例外（通常為 `InvalidOperationException` 或 `OutOfMemoryException`）。例外包在 `InnerException` 或 `AggregateException` 內時同樣判定 |
| UI 執行緒停止回應 | `Unresponsive` | 每 5 秒（`UnresponsiveTimeout` 小於 5 秒時改為該值）探測一次 UI 執行緒，連續未回應的時間達 `UnresponsiveTimeout`（預設 60 秒）時判定 |

- 停止回應的判定在偵錯工具附加期間暫停，系統睡眠後恢復的那一輪不計入。
- WebView 重建期間 UI 執行緒停止回應約 10 秒時，會寫出診斷記錄。`UnresponsiveTimeout` 為預設值時，記錄會在換手之前寫出；設為約 12 秒以下時可能來不及，見「[WebView 重建與路由還原](#webview-重建與路由還原)」。
- 失效程序的 UI 執行緒可能已經停止回應，因此換手在背景執行緒進行，結束失效程序時不經過關閉流程。`WindowCloseOptions.ShutdownAsync`、`OnExiting`、Generic Host 停止與更新的「關閉時套用」都不會執行，系統匣圖示可能殘留到滑鼠移過。
- 非 UI 執行緒的例外（`AppDomain` 與未被觀察的 `Task`）不屬於偵測範圍。

換手的流程如下。

1. 服務容器內有 `IBusyCoordinator` 時，等待進行中的作業結束，上限為 `ActiveOperationsTimeout`（預設 2 分鐘），逾時後仍繼續。
2. 檢查是否正在結束。已要求結束（`WindowCloseController.IsExitInProgress` 為 `true`、主視窗已關閉，或 Generic Host 停止要求結束）時不啟動新程序，只結束目前程序。`Application.Exit` 的關閉流程已開始時同樣不啟動新程序，等關閉流程自行結束程序，60 秒後仍存在才強制結束。
3. 檢查次數上限。`RestartWindow`（預設 10 分鐘）內已換手 `MaxRestarts` 次（預設 3 次）時，只結束目前程序，不啟動新程序。換手時間保存在使用者資料目錄的 `render-failure-restarts.json`，因此上限跨程序有效，使用 `DESKTOPKIT_USER_DATA_DIRECTORY` 導向資料目錄時一併導向。刪除該檔可重置次數。
4. 以相同的執行檔與命令列參數、`Attach` 當下的工作目錄啟動新程序，再結束目前程序；以 `dotnet App.dll` 啟動的 App，新程序的參數最前面會補上 App 的組件路徑。新程序啟動失敗時仍結束目前程序。

主視窗在失效前隱藏或最小化時，新程序的命令列帶有 `StartMinimizedOptions.Argument`（預設 `--start-minimized`），以最小化啟動；主視窗可見時不帶，即使原本的命令列含該參數。

新程序的命令列另有兩個入口保留的參數，啟動時由入口剔除，`DesktopApp.Arguments` 與單一執行個體轉送的參數都不含它們。

| 參數 | 內容 |
| --- | --- |
| `--desktopkit-restart-after=<pid>` | 失效程序的識別碼。新程序先等該程序結束，至多 `PreviousProcessExitTimeout`（預設 30 秒），再進行單一執行個體協商 |
| `--desktopkit-restart-trigger=<exception 或 unresponsive>` | 換手的來源 |

App 以 `DesktopApp.RenderFailureRestartTrigger` 讀取來源，由失效程序重新啟動時為換手來源（`RenderFailureTrigger`），否則為 `null`。這個值在啟動流程開始時才設定，`Attach` 當下為 `null`；需要在 `Attach` 當下判斷時，改讀 `Environment.GetCommandLineArgs()`。重新啟動後是否提示使用者，由 App 決定。

```csharp
options.OnStarted = app => {
    if (app.RenderFailureRestartTrigger is RenderFailureTrigger trigger) {
        // 例如記錄這次啟動由繪圖執行緒失效重新啟動
    }

    return Task.CompletedTask;
};
```

選項寫在 `DesktopAppOptions.RenderFailureRecovery`，`IsEnabled = false` 時停止偵測與換手，也不等待失效程序，重啟參數仍會自命令列剔除。`Configure` 在 Generic Host 建立之前呼叫，不能讀取 `app.Services`。

```csharp
options.RenderFailureRecovery.Configure = (recovery, _) => {
    recovery.UnresponsiveTimeout = TimeSpan.FromSeconds(30);
    recovery.MaxRestarts = 2;
};
```

| 選項 | 預設 | 說明 |
| --- | --- | --- |
| `UnresponsiveTimeout` | 60 秒 | UI 執行緒連續未回應多久判定為失效 |
| `ActiveOperationsTimeout` | 2 分鐘 | 換手前等待進行中作業的上限 |
| `MaxRestarts` | 3 | `RestartWindow` 內允許的換手次數，至少為 1 |
| `RestartWindow` | 10 分鐘 | 計算次數的時間範圍 |
| `PreviousProcessExitTimeout` | 30 秒 | 新程序等待失效程序結束的上限 |

時間類選項必須大於零，且不得超過 `int.MaxValue` 毫秒，違反時啟動流程擲出 `ArgumentOutOfRangeException`。

- `ExceptionHandler.IsEnabled = false` 時沒有例外路徑。`ExceptionHandler.Replacement` 只在替代處理常式使用傳入選項的 `RenderFailureHandler` 時才有例外路徑。停止回應的偵測不受影響。
- 不使用 `DesktopApp` 的 App 自行設定 `GlobalExceptionOptions.RenderFailureHandler`，偵測與換手由 App 負責。
- UI 執行緒已停止回應時，系統匣「結束」的處理常式無法執行，不會被視為已要求結束，程序仍會換手。
- App 自己的 `Closing` 處理常式取消了已放行的關閉時，`WindowCloseController.IsExitInProgress` 維持 `true`，之後發生繪圖執行緒失效只結束程序，不換新程序。

記錄事件如下。

| EventId | 等級 | 內容 |
| --- | --- | --- |
| 4509 | Warning | UI 例外判定為繪圖執行緒失效，已交給 `RenderFailureHandler`。繪圖失效後 UI 執行緒可能持續收到同類例外，每次都會記錄 |
| 4510 | Warning | `RenderFailureHandler` 擲出例外，改走其餘處置 |
| 4901 | Warning | 偵測到失效，開始換手，含來源 |
| 4902 | Warning | 等待進行中作業逾時，仍繼續 |
| 4903 | Information | 關閉流程已開始，不啟動新程序 |
| 4904 | Warning | 已要求結束，只結束目前程序 |
| 4905 | Warning | 已達次數上限，只結束目前程序 |
| 4906 | Warning | 讀取換手紀錄失敗，視為沒有紀錄 |
| 4907 | Warning | 寫入換手紀錄失敗，仍繼續換手 |
| 4908 | Warning | 已啟動新程序，含程序識別碼 |
| 4909 | Error | 新程序啟動失敗，仍結束目前程序 |
| 4910 | Information | 本程序由失效程序重新啟動，含來源與等待結果 |
| 4911 | Warning | 等待失效程序結束逾時，繼續啟動 |
| 4912 | Error | UI 執行緒監看器本身失敗，已停止監看 |

結束失效程序不經過關閉流程，非同步的記錄 provider 可能遺失最後幾筆記錄；套件內建的檔案記錄器為同步寫入。範例的 `--simulate-render-failure` 參數可以示範這個流程，見「[範例宿主](../index.md#範例宿主)」。
