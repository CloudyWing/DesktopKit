---
_layout: landing
---

# DesktopKit

此專案整理自我幾個桌面 App 共用的程式碼，較不熟悉的部分借助 AI 討論後補上，依自身需求維護，可能一加功能就是破壞性變更的大改版，不特別建議其他人直接相依。

DesktopKit 是 WPF Blazor Hybrid 桌面 App 的共用套件，適用以 BlazorWebView 承載、介面採用 MudBlazor 的 App，涵蓋軟體更新、設定儲存、對話框與錯誤畫面、App 外殼、WPF 宿主、Windows 系統服務、啟動流程組裝、專案範本與測試支援，讓多個 App 不必各自維護相同的程式碼。

套件只提供服務註冊與元件，App 以注入的方式補上自己的差異，例如「目前能不能套用更新」與「主題偏好存在哪裡」。WPF 宿主的功能彼此獨立，由 App 決定要使用哪些。

## 套件內容

| 套件 | 內容 |
| --- | --- |
| `CloudyWing.DesktopKit.Core` | 原子檔案儲存（含樂觀並行、損毀判別、只在檔案不存在時寫入與取代前備份）、泛型 JSON 設定儲存（含設定檔版本遷移與出廠範本）、使用者資料目錄、輪替檔案記錄、忙碌狀態協調（含依作業鍵觀察進行中的作業，以及具名作業的進度回報與個別取消）、診斷資訊與組件版本字串、原生服務介面（檔案對話框（含多選）、剪貼簿、外部啟動與檔案開啟、檔案拖放）、使用者通知介面、畫面內通知與確認對話框的核心服務、套件身分偵測、Store 授權查詢、商品查詢與 Add-on 購買介面、可復原的檔案操作與執行期切換介面語言。不依賴 Blazor、MudBlazor 與 WPF |
| `CloudyWing.DesktopKit.Security` | 以 Windows DPAPI 保護位元組與字串，字串格式為 `dpapi:` 加 Base64。只支援 Windows |
| `CloudyWing.DesktopKit.Updates` | Velopack 包裝、更新狀態機（含自動下載與手動下載兩種模式、版本說明）、套用前檢查與 Hook、啟動檢查、選用的定時檢查與關閉時套用、檔案型的更新偏好儲存、以忙碌狀態協調器判定的更新套用閘門、MSIX 版交由 Microsoft Store 更新的狀態。不依賴 Blazor 與 WPF |
| `CloudyWing.DesktopKit.MudBlazor` | 共用調色盤（主色可由 App 覆寫）、選用的繁體中文字型、繁體中文與英文兩種語系的介面文字、主題模式偏好與檔案型儲存、主題選擇元件與 AppBar 主題選單、基底 CSS、App 外殼、版面骨架（`AppLayout`、`PageHeading`）、設定區塊（外觀、關閉行為、開機自動啟動）、忙碌指示與作業進度清單、檔案拖放區、關於與診斷區塊、確認對話框橋接元件與錯誤畫面元件 |
| `CloudyWing.DesktopKit.Updates.MudBlazor` | 更新設定面板（含更新模式選擇與版本說明）、AppBar「可套用」更新提示與啟動觸發元件 |
| `CloudyWing.DesktopKit.Store` | 不依賴 WPF 的 MSIX 套件身分偵測與 Store 授權、商品查詢（尚未用真實 Store 驗證），主控台程式也可以使用，見「[系統服務](articles/system-services.md#store-授權)」。只支援 Windows |
| `CloudyWing.DesktopKit.Wpf` | WPF 的 BlazorWebView 宿主（含檔案拖放接收，以及畫面停在舊內容時的自動補畫）、視窗與關閉流程，以及檔案對話框、剪貼簿、系統匣、開機自動啟動（含 MSIX 的 StartupTask）、資源回收筒與 Store 授權等系統服務實作，見「[WPF 宿主](articles/wpf-host.md)」與「[系統服務](articles/system-services.md)」。只支援 Windows |
| `CloudyWing.DesktopKit.Hosting` | 以 `DesktopApp` 依固定順序組裝 App 的啟動與關閉流程，見「[啟動流程組裝](articles/getting-started.md#啟動流程組裝)」。只支援 Windows |
| `CloudyWing.DesktopKit.Testing.Components` | bUnit 元件測試支援：`ComponentTestBase`（內容建立、MudBlazor 服務與 Provider 繪製）、`ElementQueries`（依文字或標籤查詢按鈕、下拉選單、單選、核取方塊與選單項目）與 `TemporaryDirectory`。不依賴特定測試框架 |
| `CloudyWing.DesktopKit.Testing.Desktop` | FlaUI 桌面 UI 測試支援：以暫存資料目錄啟動 App、等待啟動完成標記、依名稱與型別等待元素、讀取 WebView 內對話框文字、關閉並等待處理序結束、主視窗或整個畫面的截圖與可重試的暫存目錄清理。不依賴特定測試框架。只支援 Windows |
| `CloudyWing.DesktopKit.Templates` | `dotnet new` 專案範本（`desktopkit-wpf`），產生以 `DesktopApp` 啟動、介面採用 MudBlazor 的 WPF Blazor Hybrid App，含版面骨架、主題切換、設定頁、關於頁與 DPI 資訊清單 |

`Core`、`Security`、`Updates`、`MudBlazor`、`Updates.MudBlazor` 與 `Testing.Components` 的目標框架都是 `net10.0`，可被 `net10.0-windows` 的 WPF App 引用。`CloudyWing.DesktopKit.Store`、`CloudyWing.DesktopKit.Wpf` 與 `CloudyWing.DesktopKit.Hosting` 的目標框架是 `net10.0-windows10.0.17763.0`，目標平台版本為 17763 與 19041 的 WPF App 都可以引用。`CloudyWing.DesktopKit.Testing.Desktop` 的目標框架是 `net10.0-windows`。`CloudyWing.DesktopKit.Templates` 是範本套件，以 `dotnet new install` 安裝。`CloudyWing.DesktopKit.Security` 的 DPAPI 實作只能在 Windows 執行。

## 文件導覽

### 使用指南

- [入門指南](articles/getting-started.md)
- [軟體更新](articles/updates.md)
- [設定儲存、記錄與機密保護](articles/storage-and-security.md)
- [對話框、通知與錯誤畫面](articles/prompts-and-errors.md)
- [外殼、設定區塊與關於頁](articles/shell-and-components.md)
- [WPF 宿主](articles/wpf-host.md)
- [系統服務](articles/system-services.md)
- [忙碌狀態與作業進度](articles/busy-and-operations.md)
- [介面文字語系](articles/localization.md)
- [測試支援](articles/testing.md)

### 範例宿主

[`samples/DesktopKit.Sample`](https://github.com/CloudyWing/DesktopKit/tree/main/samples/DesktopKit.Sample) 以模擬的更新引擎示範全部更新狀態、閘門、Hook 與主題切換，主題頁同時連動視窗標題列。範例以 `DesktopApp` 組裝啟動與關閉流程（見「[啟動流程組裝](articles/getting-started.md#啟動流程組裝)」），`App` 只保留自己的服務註冊、命令列旗標與示範接線。

首頁（`/`）列出各示範頁的入口。「設定」示範頁（`/settings`）示範外觀、關閉行為、開機自動啟動與更新模式的設定區塊，「作業進度」示範頁（`/operations`）示範具名作業的進度回報與個別取消，「關於」示範頁（`/about`）示範版本、建置資訊、診斷資訊與第三方授權聲明。「設定」示範頁也提供語言選項（跟隨系統、繁體中文、English），選擇後立即切換，示範 `IUICultureService` 與 App 自己的語系資源。「可復原操作」示範頁（`/file-undo`）示範搬移、重新命名、複製、刪除到資源回收筒與建立資料夾，以及整批或逐筆還原，執行時顯示批次進度。另有「系統服務」示範頁（`/system`）示範檔案對話框、檔案拖放、剪貼簿、通知、外部啟動、作業期間防止睡眠與更新閘門的忙碌狀態協調器模式，並以「發行版本」區塊示範 Store 授權、商品查詢、Add-on 購買，以及模擬 MSIX 版與開機自動啟動被使用者停用的狀態。「對話框與錯誤」示範頁（`/prompts`）示範通知、確認對話框與錯誤畫面，以及「宿主功能」示範頁（`/host`）示範單一執行個體的啟動參數傳遞與路由導覽、系統匣、關閉流程、忙碌狀態協調、立即重建與還原時重建、WebView 權限探測。

範例的 MSIX 版一併打包主控台示範程式 [`samples/DesktopKit.Sample.Cli`](https://github.com/CloudyWing/DesktopKit/tree/main/samples/DesktopKit.Sample.Cli)，安裝後以 `desktopkit-sample identity`、`desktopkit-sample license` 與 `desktopkit-sample echo` 執行。

範例支援 `--simulate-startup-failure` 與 `--simulate-startup-hang` 兩個參數，示範啟動失敗與逾時；`--start-minimized` 示範啟動時最小化（隱藏到系統匣），加上 `--without-tray` 則最小化到工作列；`--fix-working-directory` 示範工作目錄修正；`--simulate-render-failure` 在啟動 20 秒後擲出繪圖執行緒失效的例外，示範以新程序重新啟動；`--ui-culture=en-US` 這類參數示範 App 指定預設語言（`DesktopAppOptions.UICulture`），使用者從未選擇語言時，「設定」示範頁的語言選項會顯示該語言而非「跟隨系統」。

執行方式為 `dotnet run --project samples/DesktopKit.Sample`（需要 Windows）。

### 決策紀錄

架構決策紀錄（ADR）記載各項設計的脈絡、選定方案與後果。

- [ADR-0001 套件目標框架與相依邊界](adr/0001-package-target-framework-and-dependency-boundary.md)
- [ADR-0002 Windows 專屬相依獨立於 Security 套件](adr/0002-windows-dependency-in-security-package.md)
- [ADR-0003 具名作業以選用介面 IOperationTracker 承載](adr/0003-named-operations-via-optional-tracker-interface.md)
- [ADR-0004 啟動流程組裝入口以 Generic Host 建立服務容器](adr/0004-startup-entry-uses-generic-host.md)
- [ADR-0005 Wpf 套件以 17763 為目標框架，系統匣以內部 NotifyIcon 實作](adr/0005-wpf-target-framework-and-tray-icon.md)
- [ADR-0006 MSIX 版以 dotnet publish 加 MakeAppx 打包](adr/0006-msix-packaging-with-makeappx.md)
- [ADR-0007 執行期切換語言以程序層級文化加重建路由子樹實作](adr/0007-runtime-ui-culture-switching.md)
- [ADR-0008 繪圖執行緒失效以換新程序處理，不改用軟體繪圖](adr/0008-render-thread-failure-process-handoff.md)
- [ADR-0009 Store 查詢放在不含 WPF 的獨立套件](adr/0009-store-query-in-separate-package.md)
- [ADR-0010 檔案拖放由 WPF 接收，由頁面判斷落點](adr/0010-file-drop-received-by-wpf.md)
- [ADR-0011 MSIX 主控台預設共用執行環境，檔案衝突時停止打包](adr/0011-msix-console-shares-runtime.md)
- [ADR-0012 偵測遺失的影格後重畫，不更換 WebView 控制項](adr/0012-webview-lost-frame-recovery.md)

## 版本與相容性

版號由 MinVer 依 git tag（前綴 `v`）推導，發版即打 tag。

`0.x` 期間不保證公開 API 穩定，次版號遞增即可能包含破壞性變更，變更內容記於 [CHANGELOG.md](https://github.com/CloudyWing/DesktopKit/blob/main/CHANGELOG.md)。相依此套件時建議釘死明確版號，避免使用範圍或浮動版號。

## License

本專案授權見 [LICENSE.md](https://github.com/CloudyWing/DesktopKit/blob/main/LICENSE.md)。
