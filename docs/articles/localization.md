# 介面文字語系

本篇說明內建介面文字的語系選擇、指定語言、執行期切換語言，以及加入其他語言或覆寫內建文字。

DesktopKit 內建元件的文字、確認對話框按鈕、診斷欄位名稱與各選項類別的預設提示都有繁體中文與英文兩套，以 `IStringLocalizer` 讀取。例外訊息與記錄訊息維持繁體中文。本文件站引用的內建介面文字（例如「重試」「找不到這個頁面。」）都是繁體中文版本，英文語系下顯示對應的英文。

- 預設語言取自 `CultureInfo.CurrentUICulture`，DesktopKit 查詢文字時優先使用 `DesktopKitLocalization.UICulture`，為 `null` 時才使用 `CurrentUICulture`。`zh-TW`、`zh-Hant`、`zh-HK` 與 `zh-MO` 等繁體中文語系顯示繁體中文，其他語系（含 `zh-CN`、`zh-Hans`）顯示英文。查詢時依序嘗試目前語系、上層語系與英文的中性資源，某個語系缺少的文字退回英文。
- 打包為 MSIX 時，套件宣告支援的語言另由 `MsixLanguages` 屬性設定，不影響 DesktopKit 介面文字使用的語系，見「[發佈為 MSIX](getting-started.md#發佈為-msix)」。
- 使用 `DesktopApp` 時，以 `DesktopAppOptions.UICulture` 指定預設語言，`Attach` 套用的方式見「[啟動流程組裝](getting-started.md#啟動流程組裝)」。使用者在執行期選擇的語言以 `ui-culture.json` 保存在使用者資料目錄，下次啟動時優先於 `UICulture`。使用者選擇「跟隨系統」同樣會保存，之後使用 Windows 顯示語言，即使 App 設了 `UICulture`。使用者從未選擇過時，依序使用 `UICulture` 與 Windows 顯示語言。

```csharp
public App() {
    DesktopAppOptions options = new() {
        AppId = "MyApp",
        RootComponentType = typeof(Components.Routes.App),
        UICulture = new CultureInfo("en-US")
    };

    DesktopApp.Attach(this, options);
}
```

- 不使用 Hosting 套件時，App 在建立任何 DesktopKit 選項與元件之前，自行設定 `CultureInfo.CurrentUICulture` 與 `CultureInfo.DefaultThreadCurrentUICulture`。
- 文字參數（例如 `AboutSection.VersionLabel`、`UpdateSettingsPanel.UpToDateTextFormat`）的型別為 `string?`。未傳入（`null`）時使用語系資源，傳入任何字串（含空字串）都原樣顯示。選項類別（例如 `WebView2RuntimeOptions`、`StartupGuardOptions`）的文字屬性在建立選項物件時依當時的 UI 語系取得預設值，App 設定的值優先；「執行期切換語言」所列的屬性例外。
- 加入其他語言或覆寫內建文字時，以 `DesktopKitLocalization.AddResourceSource(typeof(...))` 登錄 App 的資源來源，須在建立任何 DesktopKit 選項物件與元件之前呼叫，例如在 `Attach` 之前。資源來源型別所在的組件須在型別的同一資料夾放置與型別同名的 resx，例如型別 `MyApp.Resources.TextOverrides` 對應 `TextOverrides.resx` 與 `TextOverrides.ja.resx`，資源 key 沿用 DesktopKit 的 key。查詢時較具體的語系優先，同一語系內 App 的資源優先於內建資源，App 沒有提供的 key 使用內建文字。
- 內建文字的 key 格式為 `<存取類別>.<成員>`，例如 `PromptTexts.Confirm`。完整清單在原始碼倉庫各套件 `Resources/` 資料夾的中性 resx（`CoreTextResources`、`UpdatesTextResources`、`WpfTextResources`、`MudBlazorTextResources`、`UpdateComponentTextResources`）。
- App 自己的介面文字可用 `DesktopKitStringLocalizer<TResource>` 讀取，查詢行為與內建文字相同，範例宿主以它註冊自己的 `IStringLocalizer<SampleTextResources>`。

### 執行期切換語言

使用 `DesktopApp` 時，容器內有 `IUICultureService`，App 以 `SetCultureAsync` 切換語言，不需重新啟動。傳入 `null` 代表跟隨系統，使用 Windows 顯示語言，App 設了 `DesktopAppOptions.UICulture` 時也一樣。

```csharp
UICultureChangeResult result = await cultureService.SetCultureAsync(new CultureInfo("en-US"));
```

- `SelectedCulture` 是使用者的選擇，`null` 代表跟隨系統或尚未選擇；`EffectiveCulture` 是目前實際使用的語言。切換成功後觸發 `CultureChanged`。
- `SystemCulture` 是 Windows 顯示語言，即跟隨系統時使用的語言。App 設了 `DesktopAppOptions.UICulture` 而使用者從未選擇時，`SelectedCulture` 為 `null`，`EffectiveCulture` 是 App 指定的預設語言。語言選擇介面在這種情況下，以 `EffectiveCulture` 對應的語言作為目前選取項。判斷條件是 `SelectedCulture` 為 `null` 且 `EffectiveCulture` 與 `SystemCulture` 的名稱不同，範例 App 的設定頁即採此做法。
- `SetCultureAsync` 先寫入 `ui-culture.json` 再套用。回傳 `Applied` 表示已切換，`Unchanged` 表示選擇與目前相同，`SaveFailed` 表示寫檔失敗，語言與事件都維持原狀。保存檔損毀或內容不是有效的語言名稱時，啟動時視為從未選擇過並寫入警告記錄，檔案保留不動。傳入沒有名稱的語言（例如 `CultureInfo.InvariantCulture`）時擲出 `ArgumentException`，不保存也不切換。
- `AppShell` 在切換後重建路由子樹，頁面重新初始化，見「[元件說明](shell-and-components.md#元件說明)」。
- 經 `DesktopKitStringLocalizer` 讀取的文字（DesktopKit 元件、`AppShell` 與 App 以 `DesktopKitStringLocalizer<TResource>` 讀取的文字）隨切換更新。日期與數字格式（`CurrentCulture`）不變。
- `TrayIconOptions.OpenText`、`ExitText`，`WindowCloseOptions` 的三個訊息，`GlobalExceptionOptions.ErrorTitle`、`ErrorMessage` 與 `BusyCoordinatorUpdateApplyGateOptions.BusyReason`、`ClosingReason` 預設為 `null`，顯示時使用目前語言的內建文字；App 指定字串後一律顯示該字串，不隨切換變動。
- 系統匣選單的自訂項目（`TrayIconOptions.MenuItems`）文字由 App 負責在地化，不會隨切換自動更新。在 `TrayIconOptions.MenuOpening` 以目前語言重設各項目的 `Text`，切換後下一次開啟的選單即為新語言，寫法見「[系統匣與關閉流程](wpf-host.md#系統匣與關閉流程)」。
- 系統匣圖示的提示文字不隨切換更新，由 App 在 `CultureChanged` 中呼叫 `TrayIconService.SetToolTip`，見「[系統匣與關閉流程](wpf-host.md#系統匣與關閉流程)」。
- 啟動時才顯示的文字（`StartupGuardOptions`、`WebView2RuntimeOptions` 與單一執行個體逾時訊息）在建立選項物件時取得預設值，不隨切換變動。更新狀態已記錄的失敗原因文字也維持記錄當時的語言。
