# 設定儲存、記錄與機密保護

本篇說明原子檔案儲存與使用者資料目錄、JSON 設定儲存與版本遷移、輪替檔案記錄，以及 DPAPI 機密保護。

## 原子設定儲存與資料目錄

`AtomicFileStore` 在根目錄內讀寫檔案，只收發位元組，序列化由 App 處理。寫入時先把內容寫進同目錄的暫存檔並強制寫到磁碟，再取代目標檔，因此寫入途中中斷不會留下寫到一半的檔案。處理序被強制終止時，殘留的 `.tmp` 暫存檔不會被讀取，也不會被自動清理。

```csharp
// store 為從 DI 取得的 AtomicFileStore
FileReadResult read = await store.ReadAsync("settings.json", cancellationToken);
ConfigReadResult<MySettings> result = read.Parse(
    bytes => JsonSerializer.Deserialize<MySettings>(bytes) ?? throw new JsonException("設定內容為 null。")
);

switch (result.Status) {
    case ConfigReadStatus.Loaded:
        Apply(result.Value!);
        break;
    case ConfigReadStatus.NotFound:
        ApplyDefaults();
        break;
    case ConfigReadStatus.Corrupt:
        // 只回報，不改名、不刪除、不重建；Error 帶有解析失敗的例外。
        ReportCorrupt(result.Error!);
        break;
}

// 傳入讀取時的雜湊，檔案在這段期間被改過就回報衝突，不寫入。
// 讀取時檔案不存在則 read.Sha256 為 null，此次寫入不檢查衝突。
AtomicWriteResult saved = await store.WriteAsync(
    "settings.json",
    JsonSerializer.SerializeToUtf8Bytes(settings),
    new AtomicWriteOptions {
        ExpectedSha256 = read.Sha256,
        Validate = bytes => IsValid(bytes)
    },
    cancellationToken
);
// saved.Status 為 Saved、Conflict 或 ValidationFailed。
```

- `Parse` 以解析函式擲出例外判定檔案損毀，區分「檔案不存在」（`NotFound`）與「檔案損毀」（`Corrupt`），空檔案交給解析函式判定。磁碟、鎖定或權限造成的 I/O 例外在讀取時直接擲出，不視為損毀。
- `ExpectedSha256` 為 SHA-256 的十六進位字串，不分大小寫。傳入時才檢查衝突，檔案不存在也視為衝突；未傳入時不檢查，最後寫入者為準。`AtomicFileStore.ComputeSha256` 可自行計算雜湊。
- `Validate` 回傳 `false` 時不寫入，結果為 `ValidationFailed`。`Validate` 內再呼叫同一個 `AtomicFileStore` 的 `Read`、`ReadAsync` 或 `WriteAsync` 會擲出 `InvalidOperationException`，這次寫入失敗，之後仍可正常使用；呼叫其他執行個體不受限制。
- 同一個 `AtomicFileStore` 執行個體的讀寫依序執行，`AddDesktopKitStorage` 註冊的是單一執行個體。同步的 `Read` 在寫入進行中會等待，在 UI 執行緒呼叫時可能短暫阻塞。不同執行個體或不同處理序同時寫同一個檔案時不提供保證，可能遺失其中一次更新。

`AtomicWriteOptions` 另有兩個選用選項，未設定時寫入行為不變。

```csharp
// 只在檔案不存在時寫入，已存在時回傳 Conflict，不寫入
AtomicWriteResult created = await store.WriteAsync(
    "state.json",
    bytes,
    new AtomicWriteOptions { CreateOnly = true },
    cancellationToken
);

// 取代既有檔案前，把寫入前的檔案保留為備份
AtomicWriteResult replaced = await store.WriteAsync(
    "settings.json",
    bytes,
    new AtomicWriteOptions {
        ExpectedSha256 = read.Sha256,
        BackupRelativePath = "backup/settings.bak"
    },
    cancellationToken
);
```

- `CreateOnly` 為 `true` 時，目標檔已存在會回傳 `Conflict`，`Sha256` 為目前檔案的雜湊，不呼叫 `Validate`。`CreateOnly` 不可與 `ExpectedSha256` 或 `BackupRelativePath` 同時設定，否則擲出 `ArgumentException`。
- `BackupRelativePath` 是相對於根目錄的路徑，不可等於目標檔。備份檔已存在時會被覆蓋，因此備份只有前一版。目標檔不存在（首次寫入）時不產生備份，既有的備份檔維持原樣。預設不保留備份。

泛型的 JSON 設定載入、存檔與版本遷移見「[JSON 設定儲存與版本遷移](#json-設定儲存與版本遷移)」。

`UserDataDirectory` 解析並建立 App 的資料目錄，預設為 `%LocalAppData%\{appName}.Data`；`UserDataDirectoryOptions.LocalApplicationDataRoot` 可改指定 `%LocalAppData%` 的根目錄，`RootOverride` 同時設定時以 `RootOverride` 為準。`UserDataDirectoryOptions.Subdirectory` 指定其下的相對子目錄，`RootOverride` 直接指定最終目錄（此時忽略 App 名稱與子目錄）。目錄在 `AtomicFileStore` 第一次寫入前才建立。

```csharp
services.AddDesktopKitStorage("MyApp", options => {
    options.Subdirectory = "data";
    options.RestrictToCurrentUser = true;   // 選用，預設為 false
});
```

以 Velopack 發佈時，Velopack 預設把 App 安裝在 `%LocalAppData%\{packId}`，解除安裝或再次執行安裝程式時會清空這個目錄。預設資料目錄名稱附加 `.Data`，因此 App 名稱與 packId 相同時，使用者資料也不在安裝目錄內。以 `RootOverride` 指定位置時，不要指到安裝目錄之內。

以 MSIX 套件身分執行時，系統會把對 `%LocalAppData%` 的寫入導向套件的 `LocalCache\Local`。使用 `DesktopApp` 時，入口自動以 `IPackageIdentity.LocalApplicationDataPath` 設定 `LocalApplicationDataRoot`，資料目錄因此位於 `<LocalCache>\Local\{appName}.Data`，使用者在檔案總管看到的路徑與程式寫入的位置一致。WebView2 的使用者資料夾同樣放在 `<LocalCache>\Local\{appName}.Data\webview2`，App 自行指定 `UserDataFolder` 時以 App 的設定為準。`ConfigureDataDirectory` 可再覆寫，且會被呼叫兩次（啟動時讀取語言偏好一次、建立容器一次），內容須不含副作用。

MSIX 套件解除安裝時，系統會刪除套件的 `LocalCache`，使用者資料一併移除，需要保留的資料請由 App 另行提供匯出或備份。

`RestrictToCurrentUser` 只支援 Windows，其他平台建立目錄時會擲出 `PlatformNotSupportedException`。啟用後目錄的存取控制清單改為受保護，且只含目前使用者，一般存取只授權目前使用者，SYSTEM 與系統管理員群組無法存取。具備並啟用備份或還原權限的處理序仍可存取，具取得擁有權權限的管理員也可接管目錄並調整權限。設定權限失敗時例外原樣擲出，不會退回未限制的目錄。啟用後每次寫入前都會確認資料目錄仍只限目前使用者，限制被放寬時重新套用。建立暫存檔之後才發現被放寬時，拒絕這次寫入、擲出 `UnauthorizedAccessException`，並刪除暫存檔（刪除失敗時只寫入記錄），下一次寫入會重新套用限制。確認只針對資料目錄本身，不逐一檢查其下已存在的檔案。

使用 `DesktopApp` 時，可用環境變數 `DESKTOPKIT_USER_DATA_DIRECTORY` 把整個資料目錄導向到指定位置，供 UI 測試避免寫入真實的使用者資料。值必須是完整路徑（`Path.IsPathFullyQualified`），空白、未設定或相對路徑時此功能不啟用，相對路徑另外記錄一筆警告。啟用時導向目錄優先於 `UserDataDirectoryOptions.RootOverride`，也優先於 App 在 `ConfigureHost` 內自行註冊的 `UserDataDirectory`。入口建立的 WebView2 使用者資料夾也改放在 `<導向目錄>\webview2`，App 自行指定 `UserDataFolder` 時以 App 的設定為準。`DesktopApp.IsUserDataDirectoryRedirected` 可判斷目前是否導向。導向只涵蓋使用者資料目錄與 WebView2 資料夾，記錄檔位置由 App 決定，不受導向影響。開機自動啟動寫入登錄，同樣不受導向影響，UI 測試時的注意事項見「[開機自動啟動、啟動時最小化與工作目錄](system-services.md#開機自動啟動啟動時最小化與工作目錄)」。

## JSON 設定儲存與版本遷移

`JsonSettingsStore<T>` 以 `AtomicFileStore` 為底層，提供缺檔預設值、樂觀並行與衝突時的重新讀取重試。序列化選項由 App 傳入，`T` 必須是參考型別。建構時不做 I/O，只驗證參數。

```csharp
// store 為從 DI 取得的 AtomicFileStore
JsonSettingsStoreOptions<MySettings> options = new() {
    SerializerOptions = new JsonSerializerOptions {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    },
    Validate = settings => settings.PageSize > 0,
    BackupRelativePath = "settings.bak",   // 選用，取代既有檔案前保留前一版
    MaxAttempts = 3                        // 選用，衝突時重試的總次數
};

JsonSettingsStore<MySettings> settingsStore = new(
    store,
    "settings.json",
    () => new MySettings(),   // 檔案不存在時使用的預設值，每次呼叫都要回傳新的執行個體
    options
);

JsonSettingsLoadResult<MySettings> loaded = await settingsStore.LoadAsync(cancellationToken);
```

選項值（含 `Versioning` 與 `FactoryTemplate`）在建立 `JsonSettingsStore<T>` 時複製，建立之後再修改 `options` 不影響已建立的儲存體，因此都要在建立之前設定。

`LoadAsync` 在檔案不存在時回傳預設值，首次存檔才建立檔案。設定 `FactoryTemplate` 時會改由範本建立檔案，設定 `Versioning` 且檔案版本較舊時會升級後寫回，見下方兩小節。結果的 `Status` 如下。

| `Status` | 意義 | `Value` |
| --- | --- | --- |
| `Loaded` | 檔案存在且已解析 | 檔案內容 |
| `NotFound` | 檔案不存在 | 預設值的新執行個體 |
| `Corrupt` | 內容無法解析、為 JSON `null` 或未通過 `Validate`，原檔不動 | `null`，`Error` 帶有原因 |
| `Migrated` | 檔案版本較舊，已依序升級並寫回 | 升級後的內容 |
| `CreatedFromTemplate` | 檔案不存在，已由出廠範本建立 | 範本內容 |
| `MigrationFailed` | 升級失敗，原檔不動 | `null`，`Error` 帶有原因 |
| `UnsupportedVersion` | 檔案版本高於目前程式認得的版本，原檔不動，不降版 | `null`，`Error` 帶有原因 |
| `Conflict` | 範本建立或升級寫回在 `MaxAttempts` 內持續衝突 | `null` |

損毀、升級失敗與版本過高都只回報，不改名、不刪除、不重建。`Sha256` 是檔案目前內容的雜湊，直接交給 `SaveAsync` 的 `expectedSha256`。要覆寫損毀的檔案時，以 `SaveAsync(value, loaded.Sha256)` 明示覆寫。

`SaveAsync` 只嘗試一次，衝突時回傳 `Conflict`。`Value` 為 `null` 的狀態不能直接存檔，載入之後依 `Status` 分流：

```csharp
switch (loaded.Status) {
    case JsonSettingsLoadStatus.Loaded:
    case JsonSettingsLoadStatus.NotFound:
    case JsonSettingsLoadStatus.Migrated:
    case JsonSettingsLoadStatus.CreatedFromTemplate: {
        MySettings settings = loaded.Value!;   // 這四種狀態一定有值
        settings.PageSize = 50;
        JsonSettingsSaveResult<MySettings> saved = await settingsStore.SaveAsync(
            settings,
            loaded.Sha256,
            cancellationToken
        );
        // saved.Status 為 Saved、Conflict 或 ValidationFailed。
        break;
    }
    case JsonSettingsLoadStatus.Corrupt:
        // 只回報。要覆寫損毀的檔案時，另外建立設定並以 SaveAsync(newSettings, loaded.Sha256) 明示覆寫。
        ReportProblem(loaded.Error!);   // ReportProblem 為 App 自己提供的方法，例如顯示提示或寫入記錄
        break;
    case JsonSettingsLoadStatus.MigrationFailed:
    case JsonSettingsLoadStatus.UnsupportedVersion:
        // 原檔不動，回報給使用者。
        ReportProblem(loaded.Error!);
        break;
    case JsonSettingsLoadStatus.Conflict:
        // 稍後重新載入。
        break;
}
```

- `expectedSha256` 取自 `LoadAsync` 結果的 `Sha256`。為 `null` 代表載入當時檔案不存在，此次存檔只在檔案仍不存在時建立，檔案已存在則回傳 `Conflict`。這與 `AtomicWriteOptions.ExpectedSha256` 的語意不同。
- `Validate` 回傳 `false` 時不寫入，結果為 `ValidationFailed`。

`UpdateAsync` 讀取目前設定、套用變更並存檔，衝突時重新讀取並重新套用，直到成功或用盡 `MaxAttempts`：

```csharp
JsonSettingsSaveResult<MySettings> updated = await settingsStore.UpdateAsync(
    settings => {
        settings.PageSize = 50;
        return settings;   // 回傳 null 代表不需要變更
    },
    cancellationToken
);
// updated.Status 為 Saved、Unchanged、Conflict、ValidationFailed 或 Unreadable，updated.Attempts 為實際嘗試次數。
```

- 委派每一輪都收到重新載入的執行個體，可就地修改後回傳。檔案不存在時收到預設值，並以只在檔案不存在時建立的方式存檔。
- 回傳 `null` 時結果為 `Unchanged`，不寫入委派的結果。檔案損毀、升級失敗或版本過高時結果為 `Unreadable`，不呼叫委派。
- 載入階段的副作用在委派之前完成。啟用 `FactoryTemplate` 時由範本建立檔案、啟用 `Versioning` 且檔案版本較舊時升級寫回，即使委派回傳 `null` 或擲出例外，檔案也可能已經建立或升級。
- 委派在讀寫閘門之外同步呼叫，不應在其中執行長時間工作。擲出的例外原樣擲出，不寫入委派的結果。
- 用盡嘗試次數時結果為 `Conflict`，App 需要處理。
- 磁碟、鎖定與權限造成的 I/O 例外原樣擲出，不視為損毀，也不重試。

### 設定檔版本與遷移

設定 `Versioning` 後，載入時依檔案內的版本欄位逐步升級，存檔時自動寫入目前版本，`T` 不需要含版本屬性。

```csharp
// 需要 using System.Text.Json.Nodes;
JsonSettingsStoreOptions<MySettings> options = new() {
    Versioning = new JsonSettingsVersioning(currentVersion: 3)
        .AddStep(1, 2, root => {
            JsonNode? name = root["name"];
            root.Remove("name");
            root["displayName"] = name;
        })
        .AddStep(2, 3, root => root["theme"] = "light")
};

JsonSettingsStore<MySettings> settingsStore = new(store, "settings.json", () => new MySettings(), options);
```

- 升級步驟在 `JsonObject` 上就地修改，不需要處理版本欄位。步驟可以跳版，例如 `AddStep(1, 3, ...)`，同一個起始版本只能註冊一次。
- 版本欄位預設為根物件下的 `schemaVersion`，`VersionPath` 可改為其他名稱或巢狀路徑，例如 `["meta", "version"]`。
- 檔案沒有版本欄位時視為損毀。沿用沒有版本欄位的舊檔案時，把 `MissingVersionAs` 設為該舊檔案的版本。`MissingVersionAs` 只在版本欄位不存在時適用，欄位存在但不是非負整數（含 JSON `null`）仍視為損毀。
- 缺少某一步驟，或步驟擲出例外，或升級後的內容無法使用時，結果為 `MigrationFailed`，原檔不動，不會寫入中間版本。步驟擲出 `OperationCanceledException` 時會原樣擲出，不回報為 `MigrationFailed`。
- 升級寫回時會依 `SerializerOptions` 重新序列化，原檔的註解與縮排不保留。設定 `BackupRelativePath` 時，寫回前的檔案會保留為備份，備份只有一份，下一次一般存檔會把它覆蓋為較新的前一版。

### 出廠範本

設定 `FactoryTemplate` 後，檔案不存在時以範本建立：

```csharp
JsonSettingsStoreOptions<MySettings> options = new() {
    FactoryTemplate = () => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "appsettings.default.json"))
};

JsonSettingsStore<MySettings> settingsStore = new(store, "settings.json", () => new MySettings(), options);
```

- 委派只在檔案不存在時呼叫，回傳 `null` 代表沒有範本，結果為 `NotFound`。委派同步呼叫，應快速完成。
- 範本必須有效，否則載入時擲出 `InvalidDataException`，不寫入。範本的版本較舊時先升級再寫入，其餘情形逐位元組原樣寫入。
- 範本以只在檔案不存在時建立的方式落地，不會覆寫其他程式剛建立的檔案。已存在但損毀的檔案不會被範本覆蓋。

### 程式碼混淆

App 發行前會混淆程式碼時，設定型別的屬性可能被改名。`JsonSettingsStore<T>` 依 `SerializerOptions` 序列化，預設以屬性名稱作為 JSON 鍵名，屬性被改名後鍵名跟著改變，更新後的 App 讀不回使用者原本的設定。以下列任一方式固定鍵名：

- 在設定型別的每個屬性加上 `[JsonPropertyName]`。明確指定的名稱不受 `PropertyNamingPolicy` 影響，要與現有檔案的鍵名相同。
- 以 System.Text.Json 原始碼產生器建立 `JsonSerializerContext`，指定給 `SerializerOptions.TypeInfoResolver`。鍵名在編譯時寫入產生的程式碼，混淆改名不影響。內容除了設定型別，還要加入 `JsonObject`，否則設定 `Versioning` 時升級會失敗，結果為 `MigrationFailed`。其餘選項（例如 `PropertyNamingPolicy`）沿用原本的設定，鍵名才會與現有檔案相同。

```csharp
public sealed class MySettings {
    [JsonPropertyName("pageSize")]
    public int PageSize { get; set; } = 20;
}

// 改用原始碼產生器時
[JsonSerializable(typeof(MySettings))]
[JsonSerializable(typeof(JsonObject))]
internal sealed partial class MySettingsContext : JsonSerializerContext {
}

JsonSettingsStoreOptions<MySettings> options = new() {
    SerializerOptions = new JsonSerializerOptions {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,   // 與原本的設定相同
        WriteIndented = true,
        TypeInfoResolver = MySettingsContext.Default
    }
};
```

DesktopKit 自己寫入的檔案（檔案操作紀錄、主題與更新偏好、視窗位置、繪圖失效重啟紀錄）已固定鍵名與列舉字串，不受混淆影響。DesktopKit 公開的列舉型別沒有加上序列化屬性，App 自行序列化這些列舉時，依 App 自己的設定決定字串。

## 輪替檔案記錄

`AddDesktopKitFileLogger` 加入把記錄寫進單一檔案的 `ILogger` provider，檔案超過大小上限時輪替。不需要額外的記錄套件，只用到 `Core` 既有的 `Microsoft.Extensions.Logging.Abstractions` 與 `Microsoft.Extensions.DependencyInjection.Abstractions`。

```csharp
// EnsureCreated 會建立資料目錄並套用選用的存取限制，回傳目錄的完整路徑
UserDataDirectory dataDirectory = new("MyApp");
string logPath = Path.Combine(dataDirectory.EnsureCreated(), "logs", "app.log");

services.AddLogging(logging => logging.AddDesktopKitFileLogger(logPath, options => {
    options.MaxFileBytes = 2 * 1024 * 1024;
    options.RetainedFileCount = 3;
    options.MinimumLevel = LogLevel.Information;
}));
```

| 選項 | 預設 | 說明 |
| --- | --- | --- |
| `FilePath` | 必填 | 記錄檔的完整路徑 |
| `MaxFileBytes` | 1 MB | 單一檔案的大小上限，必須大於 0 |
| `RetainedFileCount` | 1 | 保留的舊檔份數，0 代表輪替時直接刪除原檔 |
| `Encoding` | UTF-8 無 BOM | 寫入編碼 |
| `MinimumLevel` | `Trace` | provider 自帶的最低等級，`LogLevel.None` 代表全部不寫 |
| `ExceptionFormatter` | `null` | 把例外轉成寫入檔案的文字，未設定時寫入 `exception.ToString()` |

每筆記錄起於一行標頭，時間為 UTC，格式如下。

```text
2026-01-02T03:04:05.678Z Information Some.Category[7] 訊息文字
```

- 標頭依序為時間、記錄等級、分類與方括號內的 EventId，之後是訊息文字。訊息內的換行會取代為空格。有例外時，標頭之後逐行附加例外全文，每行以 4 個空格開頭。例外全文含訊息與堆疊，可能包含路徑或外部服務的回應，需要過濾時設定 `ExceptionFormatter`。
- `ExceptionFormatter` 的回傳值取代例外全文，回傳空字串時不寫例外內容。委派擲出例外或回傳 `null` 時只寫例外的型別名稱，不會寫入原文。委派只處理例外，呼叫端自行寫進訊息文字的內容仍照常寫入；委派可能由多個執行緒同時呼叫。下例只保留型別與堆疊，不寫例外訊息：

  ```csharp
  options.ExceptionFormatter = exception => $"{exception.GetType().FullName}{Environment.NewLine}{exception.StackTrace}";
  ```

- 寫入下一筆記錄後會超過上限時，先輪替再寫入，剛好等於上限不輪替。舊檔命名為「原檔名.1」至「原檔名.N」，數字越小越新。單筆記錄大於上限時照常寫入，下一筆才輪替。
- 選項在 `AddDesktopKitFileLogger` 呼叫時驗證，無效時立即擲出例外。註冊不做 I/O，檔案與目錄在第一筆記錄寫入時才建立。重複呼叫只註冊一個 provider，後呼叫的設定不生效。
- 寫入在呼叫端的執行緒同步進行，磁碟緩慢時會短暫阻塞呼叫端。輪替或寫入失敗時不擲出例外，該筆記錄可能遺失。
- 同一個檔案只應由單一 provider 寫入，多個 provider 或處理序寫同一個檔案時輪替可能互相干擾。
- provider 以 `Directory.CreateDirectory` 建立父目錄，不套用 `UserDataDirectoryOptions.RestrictToCurrentUser`。需要存取限制時，如上先呼叫 `UserDataDirectory.EnsureCreated()`。
- 不處理 `BeginScope`，範圍資料不會寫入記錄。需要背景佇列、依日期輪替或結構化欄位時，改用其他 provider。
- 記錄檔所在的資料夾（上例的 `Path.Combine(dataDirectory.EnsureCreated(), "logs")`）可傳給 `AboutSection.LogDirectory`，讓使用者在關於頁開啟記錄資料夾，診斷資訊也會列出該路徑，見「[關於與診斷](shell-and-components.md#關於與診斷)」。

## DPAPI 機密保護

`CloudyWing.DesktopKit.Security` 提供位元組與字串兩層介面，只支援 Windows。`DpapiSecretProtector` 使用 DPAPI 的目前使用者範圍，附加熵（entropy）由 App 傳入，套件不內建任何 App 的附加熵。保護後的資料通常只能由同一位使用者在原電腦還原；使用漫遊使用者設定檔時，同一位使用者可在網路上的另一台電腦還原。

```csharp
byte[] entropy = Encoding.UTF8.GetBytes("MyCompany.MyApp.ConnectionString.v1");
services.AddSingleton<ISecretProtector>(new DpapiSecretProtector(entropy));
services.AddSingleton<IStringSecretProtector>(
    provider => new DpapiStringProtector(provider.GetRequiredService<ISecretProtector>())
);

IStringSecretProtector protector = serviceProvider.GetRequiredService<IStringSecretProtector>();
string stored = protector.Protect("Server=.;Database=Demo;Password=p@ss");   // dpapi:AQAAANCMnd8...
bool isProtected = protector.IsProtected(stored);                            // true
string plain = protector.Unprotect(stored);
```

- 字串格式為 `dpapi:` 加 Base64，前綴區分大小寫。`Unprotect` 會先去除前後空白；缺少前綴、Base64 無效、內容損毀或附加熵不符時擲出 `CryptographicException`。
- 附加熵為 `null` 或空陣列時擲出 `ArgumentException`。要保護的內容為 `null` 時擲出 `ArgumentNullException`，空字串或空陣列擲出 `ArgumentException`。
- 套件不提供 DI 擴充方法，App 如上自行註冊。
- 非 Windows 建立 `DpapiSecretProtector` 時擲出 `PlatformNotSupportedException`，非 Windows 的呼叫端會收到 CA1416 警告。
