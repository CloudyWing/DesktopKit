# 測試支援

本篇說明 bUnit 元件測試支援與 FlaUI 桌面 UI 測試支援。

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

session.WaitForElement("設定", ControlType.Button).AsButton().Invoke();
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
- `GetDialogTexts` 找名稱為標題的元素，往上找第一個含確認按鈕（預設名稱「確定」，對應繁體中文介面）的容器，其他語系的 App 以 `confirmButtonName` 傳入實際的按鈕名稱（英文介面為 "OK"），回傳容器內的文字，找不到時回傳空集合。
- `CaptureWindow` 只擷取受測 App 的主視窗，蓋在上面的其他視窗不會出現在影像中。原生檔案對話框與訊息方塊等獨立視窗不在影像內。主視窗已關閉、隱藏、最小化或沒有回應時擲出 `InvalidOperationException`。受測 App 的資訊清單應宣告 `PerMonitorV2`（專案範本已宣告），否則所在螢幕的縮放與系統 DPI 不同時，影像可能不完整。Windows 11 之前的影像邊緣可能保留外框線。
- `CaptureScreen` 擷取整個畫面，影像可能含使用者其他視窗的資料，保存或上傳前需留意隱私。
- 兩者都把影像存成 `<yyyyMMdd-HHmmss-fff>-<名稱>.png`，預設放在 `%TEMP%\<TemporaryRootName>\screenshots`，可由 `ScreenshotDirectory` 指定，截圖不隨工作階段刪除。
- 變數名稱可由 `UserDataDirectoryVariable` 與 `StartupMarkerVariable` 改掉，需要與 App 端 `DesktopAppOptions.TestSupport` 一致。`EnvironmentVariables` 可再加入其他變數。
- 導向涵蓋的範圍，以及開機自動啟動與記錄檔不受導向影響的說明，見「[原子設定儲存與資料目錄](storage-and-security.md#原子設定儲存與資料目錄)」。
- 標記只代表根元件完成第一次繪製，需要檢查畫面內容時搭配 `CaptureWindow`。
- `DirectoryCleanup.TryDelete` 可單獨使用，目錄不存在回傳 `true`，遇到 `IOException` 或 `UnauthorizedAccessException` 時重試，全部失敗回傳 `false`。
