# 對話框、通知與錯誤畫面

本篇說明畫面內的確認對話框與 Snackbar、使用者通知、錯誤畫面，以及 `#blazor-error-ui` 與 CSP 範本。

## 確認對話框與 Snackbar

`IPromptService` 讓 App 程式碼（例如 State 類別）不依賴任何 UI 框架就能顯示通知與對話框。`AddDesktopKitMudBlazor` 已註冊服務，`AppShell` 內含顯示用的 `PromptBridge`。

```csharp
// prompts 為從 DI 取得的 IPromptService
prompts.Notify(StatusKind.Success, "已儲存。");

bool confirmed = await prompts.ConfirmAsync("刪除項目", "確定要刪除這個項目嗎？", new ConfirmOptions {
    ConfirmText = "刪除",
    CancelText = "保留"
});
bool acknowledged = await prompts.ShowMessageAsync("提示", "已完成。", new MessageOptions { OkText = "知道了" });   // 只有一個確定鈕
```

- `Notify` 以 Snackbar 顯示通知。`StatusKind` 的 `Info`、`Success`、`Warning`、`Error` 依序對應 MudBlazor 的 `Severity.Info`、`Success`、`Warning`、`Error`，App 也可直接使用 `StatusKindExtensions.ToSeverity`。
- 按鈕文字可由 App 傳入，`ConfirmAsync` 以 `ConfirmOptions` 的 `ConfirmText` 與 `CancelText` 指定，`ShowMessageAsync` 以 `MessageOptions` 的 `OkText` 指定，未傳入或空白時，確認鈕與訊息對話框的確定鈕、取消鈕顯示目前 UI 語系的預設文字，繁體中文為「確定」與「取消」，英文為 "OK" 與 "Cancel"。
- `ConfirmAsync` 在使用者按下確認鈕時回傳 `true`；按下取消鈕、按 ESC 或關閉對話框時回傳 `false`。`ShowMessageAsync` 在使用者按下確定鈕時回傳 `true`，其他情況回傳 `false`。
- 沒有顯示用的元件、顯示失敗，或 WebView 重建使顯示對話框的元件被釋放時，等待中的呼叫回傳 `false`，不會一直等待，也不向呼叫端擲出例外；`Notify` 在沒有顯示用的元件時丟棄通知。
- 有多個 WebView 時，最後一個仍存在的 `PromptBridge` 負責顯示。

## 通知

`Core` 的 `IUserNotificationService` 顯示可附識別資料的通知，使用者點擊時由 `Clicked` 交還資料。呼叫端只依賴介面，不需要參考 `Wpf`。`TrayUserNotificationService` 以系統匣氣泡實作它，需要 `TrayIconService`，由 App 以工廠方法註冊：

```csharp
services.AddSingleton<IUserNotificationService>(provider => new TrayUserNotificationService(
    provider.GetRequiredService<TrayIconService>(),
    new TrayNotificationOptions { ShowTrayIconIfHidden = true },
    provider.GetService<ILogger<TrayUserNotificationService>>()
));

// notifications 為從 DI 取得的 IUserNotificationService，mainWindow 為 App 的主視窗
notifications.Clicked += (_, e) => {
    WindowActivation.Restore(mainWindow);
    HandleClick(e.Data);
};
bool submitted = notifications.TryShow(new UserNotification("匯出完成", "點擊開啟資料夾") {
    Kind = StatusKind.Info,
    Data = "export:42"
});
```

- `Data` 是不透明字串，由 App 自行定義內容，通知服務不解讀也不序列化，可為 `null`。`UserNotification` 的標題或內容為空白時擲出 `ArgumentException`。
- `TryShow` 回傳 `true` 只代表通知已交給系統顯示，不保證使用者看見；系統的專注或勿擾設定可能抑制氣泡，呼叫端無法得知。回傳 `false` 代表沒有提交，例如系統匣圖示不可見。可由任何執行緒呼叫。
- `ShowTrayIconIfHidden` 預設為 `false`。圖示可見性規則屬 App 邏輯，通知服務不改變圖示的可見性，圖示不可見時 `TryShow` 回傳 `false`。設為 `true` 時，圖示不可見會先顯示圖示再顯示通知，顯示後不再自動隱藏。
- 系統匣同時只有一則氣泡，資料歸屬、取代與清空的規則見「[系統匣與關閉流程](wpf-host.md#系統匣與關閉流程)」。經由通知服務顯示的通知，以及直接呼叫 `TrayIconService.TryShowBalloon` 四參數多載並附帶資料的氣泡，被點擊時都會觸發 `Clicked`；以不帶資料的多載顯示的氣泡不會觸發。
- 點擊通知不會自動還原視窗，需要把視窗帶到前景時在 `Clicked` 處理常式呼叫 `WindowActivation.Restore`。
- `Clicked` 在 UI 執行緒觸發，介面不保證執行緒，處理常式需要操作視窗時自行切換。訂閱者擲出的例外只寫入記錄，不影響其他訂閱者。`Dispose` 取消對系統匣的訂閱。
- 改用其他通知機制時，新增另一個 `IUserNotificationService` 實作並更換服務註冊，呼叫端與 `Clicked` 處理常式不需修改。

## 錯誤畫面

`PageErrorBoundary` 包住頁面內容，內容發生未處理的例外時改顯示「這個畫面發生錯誤」與「重試」按鈕，按下「重試」重新繪製該區塊。例外交給 `ILogger<PageErrorBoundary>` 記錄（Error 等級），畫面上不顯示例外訊息、型別名稱或堆疊。

`AppLayout` 預設以 `PageErrorBoundary` 包住內容區，AppBar 與導覽留在邊界外，不需要另外放置。需要自己處理內容區的錯誤時，把 `WrapInErrorBoundary` 設為 `false`。

自行撰寫 layout 時，在 `@Body` 外包一層：

```razor
<MudMainContent>
    <PageErrorBoundary>
        @Body
    </PageErrorBoundary>
</MudMainContent>
```

- AppBar 與導覽留在邊界外，錯誤發生時仍可切換頁面。
- 切換頁面時會自動重置，錯誤畫面不會跨頁殘留。
- 元件需要 App 已註冊記錄服務（`AddLogging`）。

## `#blazor-error-ui` 與 CSP 範本

Blazor 發生未處理的例外時會顯示 `id="blazor-error-ui"` 的元素。下列範本列出要加進 App `wwwroot/index.html` 的項目，與既有的 `<base>`、樣式表與 script 標籤一起放。樣式由 `desktopkit.css` 提供（見「[引用基底 CSS](getting-started.md#引用基底-css)」），不需要另寫。

```html
<head>
    <meta http-equiv="Content-Security-Policy" content="default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self'" />
    <link rel="stylesheet" href="_content/CloudyWing.DesktopKit.MudBlazor/desktopkit.css" />
</head>
<body>
    <div id="app"></div>
    <div id="blazor-error-ui" role="alert">畫面發生未預期的錯誤。<a href="" class="reload">重新載入</a><button type="button" class="dismiss" aria-label="關閉">×</button></div>
</body>
```

`#blazor-error-ui` 預設為 `display: none`，Blazor 發生未處理的例外時才會顯示，外觀可在 App 的 CSS 以 `#blazor-error-ui` 選擇器覆寫。MudBlazor 元件會輸出行內 `<style>` 與 `style` 屬性，範本以 `style-src 'self' 'unsafe-inline'` 允許這些樣式。CSP 內容需依 App 實際載入的資源調整，套用後請在 WebView2 實機確認畫面沒有被 CSP 阻擋。
