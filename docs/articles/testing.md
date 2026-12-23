# 測試支援

本篇說明 bUnit 元件測試支援、FlaUI 桌面 UI 測試支援，以及檔案寫入衝突的測試方式。

## 元件測試支援

`CloudyWing.DesktopKit.Testing.Components` 提供 bUnit 元件測試的共用基礎，不依賴特定測試框架。`ComponentTestBase` 的 `SetUpContext` 建立 `BunitContext`（JS interop 為寬鬆模式）並註冊 MudBlazor 服務，`TearDownContextAsync` 釋放。每個測試需要新的內容，因此由各框架的生命週期屬性呼叫這兩個方法。

NUnit：

```csharp
public sealed class MyComponentTests : ComponentTestBase {
    [SetUp]
    public void SetUp() => SetUpContext();

    [TearDown]
    public async Task TearDown() => await TearDownContextAsync();

    [Test]
    public void Render_Default_ShowsTitle() {
        IRenderedComponent<MyComponent> cut = Context.Render<MyComponent>();
        Assert.That(cut.Markup, Does.Contain("標題"));
    }
}
```

xUnit 在建構函式呼叫 `SetUpContext`。清理時，xUnit v3 實作 `IAsyncDisposable` 呼叫 `TearDownContextAsync`（如下例）；xUnit v2 不會呼叫只實作 `IAsyncDisposable` 的 `DisposeAsync`，改實作 `IAsyncLifetime`，在其 `DisposeAsync` 呼叫 `TearDownContextAsync`。MSTest 以 `[TestInitialize]` 與 `[TestCleanup]` 呼叫。

```csharp
public sealed class MyComponentTests : ComponentTestBase, IAsyncDisposable {
    public MyComponentTests() => SetUpContext();

    public async ValueTask DisposeAsync() => await TearDownContextAsync();
}
```

- 需要註冊自己的服務時覆寫 `ConfigureContext(BunitContext)`，在 `SetUpContext` 內呼叫。
- `Context` 在 `SetUpContext` 之前存取、或前一個內容尚未釋放就再次呼叫 `SetUpContext` 時擲出 `InvalidOperationException`。`TearDownContextAsync` 在沒有建立內容時不做事。
- `RenderPopoverProvider`、`RenderDialogProvider` 與 `RenderSnackbarProvider` 繪製 MudBlazor 的 Provider 元件，對話框與選單類元件的測試需要先繪製它們。

`ElementQueries` 是 `IRenderedComponent<T>` 與 `IElement` 的擴充方法，涵蓋 MudBlazor 元件常見的查詢，例如 `FindButton`、`FindCheckbox`、`FindRadio`、`GetSelect`、`OpenSelect`、`PickOption`、`OpenMenu` 與 `FindMenuItem`。`FindByLabel` 先找 `aria-label` 相同的元素，找不到時找文字相同的 `<label for>` 所指的元素，仍找不到擲出 `InvalidOperationException`。

`TemporaryDirectory` 在系統暫存目錄的 `<前綴>\<Guid>` 建立一個獨立的目錄，`Dispose` 時刪除，刪除失敗時重試後放棄，不擲出例外。前綴為空白、`.`、`..` 或含檔名不允許的字元時擲出 `ArgumentException`。

```csharp
using TemporaryDirectory directory = TemporaryDirectory.Create("MyApp.Tests");
string path = Path.Combine(directory.Path, "settings.json");
```

## 桌面 UI 測試支援

`CloudyWing.DesktopKit.Testing.Desktop` 以 FlaUI 啟動編譯好的 App 並操作視窗，不依賴特定測試框架，需要在互動式桌面工作階段執行。`DesktopAppSession.Launch` 為每次測試建立獨立的暫存目錄，把使用者資料目錄與啟動完成標記以環境變數交給 App（環境變數見「[啟動流程組裝](getting-started.md#啟動流程組裝)」），等標記出現後取得主視窗。受測 App 需要使用 `DesktopApp` 入口，才會讀取這兩個變數。

```csharp
DesktopAppLaunchOptions options = new() {
    ExecutablePath = @"..\..\src\MyApp\bin\Release\net10.0-windows10.0.17763.0\MyApp.exe",
    TemporaryRootName = "MyApp.UiTests"
};

using DesktopAppSession session = DesktopAppSession.Launch(options);

AutomationElement saveButton = session.WaitForElement("儲存", ControlType.Button);
Thread.Sleep(500);   // 第一次查詢元素後先等待，再操作
saveButton.AsButton().Invoke();
session.WaitForElement("確認儲存", ControlType.Text);   // 確認操作已生效

IReadOnlyList<string> texts = session.GetDialogTexts("確認儲存");
string screenshot = session.CaptureWindow("settings");

bool exited = session.CloseAndWaitForExit();
```

- `WorkingRoot` 為 `%TEMP%\<TemporaryRootName>\<Guid>`，`TemporaryRootName` 的限制與 `TemporaryDirectory` 的前綴相同。`DataDirectory` 為其下的 `data`，`MarkerPath` 為其下的 `startup-marker.json`。`Dispose` 在處理序未結束時先嘗試關閉主視窗，仍未結束就結束整個處理序樹，最後以可重試的方式刪除 `WorkingRoot`，不擲出例外。
- `Launch` 的例外如下。

  | 情況 | 例外 |
  | --- | --- |
  | 執行檔不存在 | `FileNotFoundException` |
  | App 在標記出現之前結束 | `InvalidOperationException`，訊息含結束碼，也可能是同一個 App 已有執行個體在執行 |
  | App 在標記出現之後隨即結束 | `InvalidOperationException`，訊息含結束碼 |
  | 在 `StartupTimeout`（預設 60 秒）內沒有標記或找不到主視窗 | `TimeoutException` |

  擲出前已結束處理序並清理目錄。
- `WaitForElement` 依名稱與控制項型別等待元素，預設等 20 秒，逾時擲出 `TimeoutException`。
- 工作階段第一次查詢 WebView 內的元素後立即操作，操作可能沒有作用，也不會擲出例外。第一次 `WaitForElement` 返回後先等待約 0.5 秒再操作，並等待操作後應出現的元素以確認結果。
- `GetDialogTexts` 找名稱為標題的元素，往上找第一個含確認按鈕（預設名稱「確定」，對應繁體中文介面）的容器，其他語系的 App 以 `confirmButtonName` 傳入實際的按鈕名稱（英文介面為 "OK"），回傳容器內的文字，找不到時回傳空集合。
- `CaptureWindow` 只擷取受測 App 的主視窗，蓋在上面的其他視窗不會出現在影像中。原生檔案對話框與訊息方塊等獨立視窗不在影像內。主視窗已關閉、隱藏、最小化或沒有回應時擲出 `InvalidOperationException`。受測 App 的資訊清單應宣告 `PerMonitorV2`（專案範本已宣告），否則所在螢幕的縮放與系統 DPI 不同時，影像可能不完整。Windows 11 之前的影像邊緣可能保留外框線。
- `CaptureScreen` 擷取整個畫面，影像可能含使用者其他視窗的資料，保存或上傳前需留意隱私。
- 兩者都把影像存成 `<yyyyMMdd-HHmmss-fff>-<名稱>.png`，預設放在 `%TEMP%\<TemporaryRootName>\screenshots`，可由 `ScreenshotDirectory` 指定，截圖不隨工作階段刪除。
- 截圖期間螢幕必須保持開啟。螢幕因閒置而關閉時，影像中的視窗內容可能是空白的白色畫面，執行測試的電腦應停用自動關閉螢幕。
- 變數名稱可由 `UserDataDirectoryVariable` 與 `StartupMarkerVariable` 改掉，需要與 App 端 `DesktopAppOptions.TestSupport` 一致。`EnvironmentVariables` 可再加入其他變數。
- 導向涵蓋的範圍，以及開機自動啟動與記錄檔不受導向影響的說明，見「[原子設定儲存與資料目錄](storage-and-security.md#原子設定儲存與資料目錄)」。
- 標記只代表根元件完成第一次繪製，需要檢查畫面內容時搭配 `CaptureWindow`。
- `DirectoryCleanup.TryDelete` 可單獨使用，目錄不存在回傳 `true`，遇到 `IOException` 或 `UnauthorizedAccessException` 時重試，全部失敗回傳 `false`。

### 測試最小化啟動

以 `--start-minimized` 等方式最小化啟動的 App 改用 `LaunchMinimized`。視窗還原之前 Blazor 不會執行（見「[啟動時最小化](system-services.md#啟動時最小化)」），啟動完成標記不會寫入，使用 `Launch` 會等到 `StartupTimeout` 後擲出 `TimeoutException`。

```csharp
DesktopAppLaunchOptions options = new() {
    ExecutablePath = @"..\..\src\MyApp\bin\Release\net10.0-windows10.0.17763.0\MyApp.exe",
    Arguments = ["--start-minimized"],
    TemporaryRootName = "MyApp.UiTests"
};

using DesktopAppSession session = DesktopAppSession.LaunchMinimized(options);
DesktopWindowState state = session.MainWindowState;   // Minimized（工作列）或 Hidden（系統匣）

session.RestoreMainWindow();
session.WaitForElement("設定", ControlType.Button);   // 確認畫面已載入
string screenshot = session.CaptureWindow("restored");
```

- `LaunchMinimized` 等待 App 完成初次顯示。受測 App 需要使用 0.3.0 以上的 `DesktopApp` 入口，較舊的版本會等到 `StartupTimeout` 後擲出 `TimeoutException`。參數由 `Arguments` 傳入，`LaunchMinimized` 不自行加入。
- App 顯示了一般視窗時擲出 `InvalidOperationException`，並結束處理序與刪除暫存目錄。
- `MainWindowState` 每次讀取都重新查詢，值為 `Visible`、`Minimized` 或 `Hidden`。處理序已結束、工作階段已釋放或主視窗已關閉時擲出 `InvalidOperationException`。
- `RestoreMainWindow` 還原視窗，等到畫面完成第一次繪製後返回，預設時限為 `StartupTimeout`，逾時擲出 `TimeoutException`。
- 視窗隱藏時，`RestoreMainWindow` 以相同的執行檔與環境變數、不帶參數啟動第二個執行個體，由 App 的單一執行個體機制還原視窗。App 必須使用內建的單一執行個體，且收到啟用要求時會還原主視窗（預設行為）；停用或取代 `SingleInstance`、停用 `Activation`，或以 `Activation.Replacement` 改為不還原時，隱藏的視窗無法以這個方法還原。`ExecutablePath` 需指向 App 自己的執行檔，不可為 `dotnet.exe`。還原後等待第二個處理序結束的時間不計入時限，最多約 10 秒，無法確認它已結束時擲出 `InvalidOperationException`。
- 縮到系統匣啟動、視窗尚未顯示過時，`MainWindow`、`WaitForElement`、`GetDialogTexts` 與 `CaptureWindow` 立即擲出 `InvalidOperationException`。視窗隱藏時 `CloseAndWaitForExit` 立即回傳 `false`，`Dispose` 直接結束處理序。

## 測試檔案寫入衝突

App 以 `ExpectedSha256` 偵測「讀取之後檔案被別人改動」時，測試在讀取與寫入之間改寫檔案即可重現，不需要替換 `AtomicFileStore`。

使用 `JsonSettingsStore<T>.UpdateAsync` 時，更新委派就在讀取與寫入之間執行。在第一次呼叫時改寫檔案，可驗證重試後保留了對方的變更。範例的 `settingsStore` 為受測的 `JsonSettingsStore<MySettings>`，`settingsPath` 為它的檔案路徑，`externalJson` 為內容不同且能還原成 `MySettings` 的 JSON：

```csharp
int calls = 0;
JsonSettingsSaveResult<MySettings> result = await settingsStore.UpdateAsync(settings => {
    if (++calls == 1) {
        File.WriteAllText(settingsPath, externalJson);   // 模擬其他程式寫入
    }

    settings.PageSize = 50;
    return settings;
});
// result.Status 為 Saved，result.Attempts 為 2。
```

自行組合 `ReadAsync` 與 `WriteAsync` 的類別，把「由讀到的內容產生新內容」的步驟設計成委派參數，測試就能以相同方式改寫檔案。

`AtomicWriteOptions.Validate` 在雜湊比對之後才執行，在其中改寫檔案不會得到 `Conflict`。雜湊比對與取代檔案之間的外部寫入不在 `ExpectedSha256` 的偵測範圍內。
