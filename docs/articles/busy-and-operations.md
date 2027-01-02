# 忙碌狀態與作業進度

本篇說明忙碌狀態協調、作業鍵觀察與具名作業的進度回報與取消。

## 忙碌狀態協調

`IBusyCoordinator` 記錄進行中的作業，並讓需要獨佔的動作（套用更新、關閉前等待）等作業結束。`AddDesktopKitBusyCoordinator` 註冊 `BusyCoordinator`，`IBusyCoordinator` 與 `BusyCoordinator` 解析為同一個執行個體。`BusyCoordinator` 同時實作選用介面 `IOperationKeyMonitor`、`IOperationTracker` 與 `IAcceptingMonitor`，三者以同一個執行個體一併註冊。App 已註冊自己的 `IBusyCoordinator` 時不覆蓋，也不註冊 `BusyCoordinator` 與這三個介面，由 App 自行提供。更新閘門以 `AddDesktopKitBusyUpdateApplyGate` 接上（見「[決定何時可以套用更新](updates.md#決定何時可以套用更新)」），WebView 重建與關閉流程以 `Recovery.BusyCoordinator` 與 `WindowCloseOptions.BusyCoordinator` 接上。

```csharp
services.AddDesktopKitBusyCoordinator();

// 登記一個作業，釋放租約時作業結束
await using IOperationLease lease = await coordinator.BeginOperationAsync(
    new BusyOperationOptions { Key = "export" },
    cancellationToken
);
await ExportAsync(lease.CancellationToken);
```

- `BeginOperationAsync` 以 `BusyOperationOptions` 指定作業鍵，省略選項或 `Key` 為 `null` 時不限制並行。`Key` 相同的作業序列化，後到者等前者釋放，`Key` 不同的作業並行。`Key` 以序數比較，不可為空白字串。等待序列化期間作業已計入 `ActiveOperationCount`。
- 租約的 `CancellationToken` 連結呼叫端的權杖，協調器以取消進行中作業的方式停止時也會被取消，租約釋放後為已取消。
- `IsBusy` 在有進行中的作業或有獨佔保留時為 `true`，同步讀取、不擲出例外，只在內部鎖內讀取狀態，不會等待作業結束。`BusyChanged` 在 `IsBusy` 轉換時觸發，事件不帶值，處理常式一律讀取 `IsBusy` 取得最新狀態。跨執行緒的送達順序不保證，可能收到與目前狀態相同的事件。處理常式擲出的例外會被記錄，不影響其他處理常式。
- `AcquireExclusiveAsync` 先等前一個獨佔釋放，再讓新作業等待，最後等進行中的作業全部結束。取得期間 `IsBusy` 為 `true`，釋放後新作業才能進入。
- `StopAccepting()` 之後登記作業與取得獨佔都擲出 `OperationCanceledException`，正在等待登記作業或取得獨佔的呼叫也會被喚醒並擲出；`WaitForIdleAsync` 不受影響，仍等到進行中的作業結束。預設會取消進行中作業的權杖，傳入 `new StopAcceptingOptions { CancelActiveOperations = false }` 則不取消，之後再呼叫 `StopAccepting()` 才取消。已被取消的租約不會還原。
- `IAcceptingMonitor.AcceptingChanged` 在 `IsAccepting` 實際改變時觸發。`StopAccepting()` 與 `ResumeAccepting()` 不觸發 `BusyChanged`，需要反映接受狀態的畫面訂閱 `AcceptingChanged`。
- `ResumeAccepting()` 恢復接受新作業，恢復後登記的租約，其權杖為未取消狀態。未曾停止時無作用。
- `WaitForIdleAsync` 等到進行中的作業數為 0，只計作業，持有獨佔租約不阻擋。

封裝的更新閘門 `BusyCoordinatorUpdateApplyGate`（由 `AddDesktopKitBusyUpdateApplyGate` 註冊）把 `IBusyCoordinator` 轉接為 `IUpdateApplyGate`。專案範本已註冊此閘門。閘門只看得到登記到 `IBusyCoordinator` 的作業，沒有登記的作業進行中時仍可套用更新並重新啟動。閘門的行為如下。

- `GetAvailability()` 預設只依 `IsBusy` 判定。有進行中的作業時回報不可套用，原因為 `BusyReason`（協調器已停止接受新作業時為 `ClosingReason`），兩者未設定時為目前 UI 語系的預設文字。更新面板因此停用「套用並重新啟動」，與「[決定何時可以套用更新](updates.md#決定何時可以套用更新)」中「可等待」的自寫閘門讓按鈕保持可按不同。作業排空後 `IsBusy` 為 `false`，因此關閉時套用在 `StopAccepting()` 之後仍可套用。
- `WaitForBusyOperations` 設為 `true`（預設 `false`）時，有作業進行中仍回報可套用，按鈕保持可按，按下後等待作業結束才套用。等待上限為 `DesktopKitUpdateOptions.ApplyGateTimeout`（預設 30 秒），等待期間新作業不會開始。協調器已停止接受新作業後，仍依 `IsBusy` 判定。關閉時套用只看 `GetAvailability()` 而不等待，因此啟用後若在協調器仍接受作業時關閉，不會因作業進行中而略過套用。協調器實作 `IAcceptingMonitor` 時，接受狀態改變也會觸發閘門的 `AvailabilityChanged`，例如關閉逾時後恢復接受作業，按鈕隨即恢復可按；App 自行實作的協調器需要相同行為時一併實作該介面。
- `EnterAsync` 取得協調器的獨佔租約，套用期間 `IsBusy` 為 `true`，新作業等待，套用途中不會開始新作業。等待涵蓋檢查之後才開始的作業，以及程式化呼叫 `ApplyAndRestartAsync` 的情形。協調器已停止接受時回傳拒絕。等待獨佔期間協調器被停止（呼叫端的權杖未取消）時同樣回傳拒絕；呼叫端的權杖或 `ApplyGateTimeout` 造成的取消原樣擲出，`UpdateService` 據此區分取消與逾時。
- `AvailabilityChanged` 在第一個訂閱者出現時才訂閱協調器的 `BusyChanged`，最後一個訂閱者移除時取消，閘門本身不需要釋放。
- 使用者關閉視窗時，等待排空的 `EnterAsync` 因協調器停止而回傳拒絕，關閉繼續。套用已取得獨佔租約時，關閉流程不等待獨佔租約，因此不等待套用結束。

### 作業鍵觀察

`IOperationKeyMonitor` 讓外部得知某個鍵的作業是否進行中。

```csharp
IOperationKeyMonitor monitor = provider.GetRequiredService<IOperationKeyMonitor>();
monitor.KeyActivityChanged += (_, e) => Console.WriteLine($"{e.Key}: {e.IsActive}");
bool exporting = monitor.IsKeyActive("export");
```

- `IsKeyActive(key)` 的起點與 `ActiveOperationCount` 一致。作業登記成功即算，含等待同鍵序列化的作業；租約釋放或登記失敗（例如被取消）後離開。`key` 以序數比較，`null` 擲出 `ArgumentNullException`，空白擲出 `ArgumentException`。
- `KeyActivityChanged` 在某個鍵的進行中作業數由 0 變為 1 以上、或由 1 以上變為 0 時觸發。事件不保證跨執行緒的送達順序，處理常式應讀取 `IsKeyActive` 取得最新狀態。處理常式擲出的例外會被記錄，不影響其他處理常式。
- 沒有鍵的作業（`Key` 為 `null`）與獨佔租約不屬於任何鍵，不產生鍵事件，也無法被依鍵的功能（例如「[作業期間防止睡眠](system-services.md#作業期間防止睡眠)」）指定。

### 具名作業

`IOperationTracker` 在 `IBusyCoordinator` 之上為作業加上顯示名稱、進度與個別取消，供忙碌指示與作業進度清單使用。

```csharp
IOperationTracker tracker = provider.GetRequiredService<IOperationTracker>();

await using ITrackedOperation operation = await tracker.BeginTrackedOperationAsync(
    "匯出資料表結構",
    new TrackedOperationOptions { Key = "export" },
    cancellationToken
);
for (int i = 1; i <= tableCount; i++) {
    operation.CancellationToken.ThrowIfCancellationRequested();
    operation.ReportProgress(i * 100 / tableCount, $"第 {i} 個資料表");
    await ExportTableAsync(i, operation.CancellationToken);
}
```

- `BeginTrackedOperationAsync` 的 `displayName` 不可為 `null` 或空白，`TrackedOperationOptions.Key` 的語意與 `BusyOperationOptions.Key` 相同。作業在等待同鍵序列化期間就已出現在清單中，取得租約後才回傳。
- `ReportProgress` 的 `percent` 介於 0 至 100，超出範圍時夾在範圍內，`null` 表示進度不確定；`detail` 是顯示在進度列下方的補充說明。租約釋放後呼叫沒有作用。
- `TryCancel(id)` 取消指定作業的租約權杖，回傳 `true`；作業已不在清單內時回傳 `false`。它只影響該作業，其他作業不受影響。作業須自行監看 `CancellationToken` 並結束。
- `GetActivity()` 回傳進行中的作業總數（含未具名的作業）與依登記先後排列的具名作業清單。`ActivityChanged` 在作業數、清單、進度或取消要求改變時觸發。
- `BusyIndicator` 放在 AppBar（`AppLayout` 已包含），沒有作業時不顯示，只有一個作業時顯示它的名稱，兩個以上時顯示「N 個作業進行中」。`OperationProgressList` 放在頁面內，每個作業一列，含名稱、百分比或「處理中…」、補充說明與「取消」按鈕，沒有作業時顯示空狀態文字（可用 `EmptyContent` 取代）。兩者都需要已註冊 `IOperationTracker`；`BusyIndicator` 未註冊時不輸出，`OperationProgressList` 未註冊時無法使用。
- 自訂 `IBusyCoordinator` 的 App 需要這些功能時，自行讓該實作同時實作並註冊 `IOperationTracker`。

### 其他接線

WebView 重建延後，協調器忙碌時不重建，細節見「[WebView 重建與路由還原](wpf-host.md#webview-重建與路由還原)」：

```csharp
options.Recovery.BusyCoordinator = coordinator;
```

關閉前等待作業，逾時或失敗後自動恢復接受作業（Windows 登出或關機時的等待除外），細節見「[系統匣與關閉流程](wpf-host.md#系統匣與關閉流程)」：

```csharp
new WindowCloseOptions {
    BusyCoordinator = coordinator,
    ShutdownAsync = token => backgroundWorker.StopAsync(token)   // 選用，在作業結束之後執行
}
```

背景服務持續登記作業時，以停止權杖判斷是否離開迴圈。關閉流程先停止接受作業，等作業結束後才停止 Generic Host，這段期間登記作業會擲出 `OperationCanceledException`，但 `stoppingToken` 尚未取消。關閉逾時或失敗後會恢復接受作業，迴圈必須仍在執行才能繼續工作：

```csharp
protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
    while (!stoppingToken.IsCancellationRequested) {
        try {
            await using IOperationLease lease = await coordinator.BeginOperationAsync(cancellationToken: stoppingToken);
            await SyncAsync(lease.CancellationToken);
        } catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested) {
            // 協調器停止接受作業，或進行中的租約被取消，稍後重試。
        }

        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
    }
}
```

作業本身也可能因其他原因擲出 `OperationCanceledException`（例如 `HttpClient` 逾時），需要分別處理時，在作業內部先攔截。

使用 `DesktopApp` 且服務容器內有 `IBusyCoordinator` 時，繪圖執行緒失效而換新程序之前會等待進行中的作業結束，等待上限為 `RenderFailureRecoveryOptions.ActiveOperationsTimeout`，細節見「[繪圖執行緒失效後換新程序](wpf-host.md#繪圖執行緒失效後換新程序)」。
