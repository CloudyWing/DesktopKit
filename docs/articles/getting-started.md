# 入門指南

本指南說明如何安裝 DesktopKit、以專案範本或 `DesktopApp` 建立 App，以及註冊服務、放入元件與引用基底 CSS。

## 安裝

```bash
dotnet add package CloudyWing.DesktopKit.Core
dotnet add package CloudyWing.DesktopKit.Security
dotnet add package CloudyWing.DesktopKit.Updates
dotnet add package CloudyWing.DesktopKit.Store
dotnet add package CloudyWing.DesktopKit.MudBlazor
dotnet add package CloudyWing.DesktopKit.Updates.MudBlazor
dotnet add package CloudyWing.DesktopKit.Wpf
dotnet add package CloudyWing.DesktopKit.Hosting
dotnet add package CloudyWing.DesktopKit.Testing.Components
dotnet add package CloudyWing.DesktopKit.Testing.Desktop
```

專案範本以 `dotnet new install` 安裝，見「[專案範本](#專案範本)」。

各用途需要安裝的套件如下。

- 只需要更新功能的 App 安裝 `CloudyWing.DesktopKit.Updates`，它會一併帶入 `CloudyWing.DesktopKit.Core`。
- 使用 MudBlazor 介面的 App 安裝 `CloudyWing.DesktopKit.Updates.MudBlazor`，它會一併帶入 `Updates`、`MudBlazor` 與 `Core`。
- 只需要主題與介面元件、不需要更新功能的 App 安裝 `CloudyWing.DesktopKit.MudBlazor`，它會一併帶入 `Core`。
- 需要機密保護的 App 另外安裝 `CloudyWing.DesktopKit.Security`，其他套件都不會帶入它。
- 主控台或背景程式只需要 Store 查詢與套件身分判定時安裝 `CloudyWing.DesktopKit.Store`，它會一併帶入 `Core`，不依賴 WPF。
- 需要 WPF 宿主功能的 App 安裝 `CloudyWing.DesktopKit.Wpf`，它會一併帶入 `Core` 與 `Store`，不依賴 MudBlazor 與 Velopack。
- 要用 `DesktopApp` 組裝啟動流程的 App 安裝 `CloudyWing.DesktopKit.Hosting`，它會一併帶入 `Wpf`、`Store`、`Updates`、`MudBlazor`、`Core` 與 `Microsoft.Extensions.Hosting`。
- 測試專案安裝 `CloudyWing.DesktopKit.Testing.Components`（bUnit 元件測試，會帶入 `bunit` 與 `MudBlazor`）或 `CloudyWing.DesktopKit.Testing.Desktop`（FlaUI 桌面 UI 測試，會帶入 `Core` 與 `FlaUI.UIA3`），兩者都不帶入測試框架。

### 套件與命名空間

套件的主要型別位於與套件 ID 同名的命名空間。本篇後續與其他文章的範例省略 `using`，型別所在的命名空間見下表。

| 套件 ID | 命名空間 |
| --- | --- |
| `CloudyWing.DesktopKit.Core` | `CloudyWing.DesktopKit.Core` |
| `CloudyWing.DesktopKit.Security` | `CloudyWing.DesktopKit.Security` |
| `CloudyWing.DesktopKit.Updates` | `CloudyWing.DesktopKit.Updates` |
| `CloudyWing.DesktopKit.Store` | `CloudyWing.DesktopKit.Store` |
| `CloudyWing.DesktopKit.MudBlazor` | `CloudyWing.DesktopKit.MudBlazor` |
| `CloudyWing.DesktopKit.Updates.MudBlazor` | `CloudyWing.DesktopKit.Updates.MudBlazor` |
| `CloudyWing.DesktopKit.Wpf` | `CloudyWing.DesktopKit.Wpf` |
| `CloudyWing.DesktopKit.Hosting` | `CloudyWing.DesktopKit.Hosting` |
| `CloudyWing.DesktopKit.Testing.Components` | `CloudyWing.DesktopKit.Testing.Components` |
| `CloudyWing.DesktopKit.Testing.Desktop` | `CloudyWing.DesktopKit.Testing.Desktop` |

## 專案範本

`CloudyWing.DesktopKit.Templates` 提供 `dotnet new` 範本，產生一個以 `DesktopApp` 啟動的 App。

```bash
dotnet new install CloudyWing.DesktopKit.Templates
dotnet new desktopkit-wpf -n MyApp --DisplayName "我的 App" --UpdateRepositoryUrl https://github.com/your-name/your-app
```

| 參數 | 預設 | 說明 |
| --- | --- | --- |
| `-n` | 目前目錄名稱 | 專案名稱，同時是命名空間與 `AppId`，資料目錄為 `<專案名稱>.Data` |
| `--DisplayName` | `DesktopKit App` | 視窗標題、頁面標題、關於頁、系統匣提示、關閉流程提示框標題與 MSIX 應用程式顯示的名稱 |
| `--UpdateRepositoryUrl` | `https://github.com/OWNER/REPO` | 發佈更新的 GitHub 儲存庫網址，必須是 HTTPS |
| `--MsixIdentityName` | 專案名稱 | MSIX 的套件識別名稱（Identity Name），上架 Microsoft Store 時須改為合作夥伴中心保留的名稱 |
| `--MsixPublisher` | `CN=` 加專案名稱 | MSIX 的發行者（Publisher），格式為 `CN=...`，簽章憑證的 Subject 與上架時須一致 |
| `--MsixPublisherDisplayName` | 專案名稱 | MSIX 的發行者顯示名稱 |
| `--DesktopKitVersion` | 範本套件的版本 | 專案引用的 `CloudyWing.DesktopKit.Hosting` 與 `CloudyWing.DesktopKit.Updates.MudBlazor` 版本 |

產生的專案內容如下。

- 專案檔與 DPI 資訊清單（`app.manifest`，宣告每螢幕 DPI 感知），目標框架為 `net10.0-windows10.0.17763.0`。
- `App.xaml.cs` 以 `DesktopApp.Attach` 啟動，已註冊 MudBlazor、主題與更新偏好的檔案儲存、忙碌狀態協調、系統服務、更新服務與封裝的更新閘門（`AddDesktopKitBusyUpdateApplyGate`）。登記到 `IBusyCoordinator` 的作業進行中時不能套用更新，沒有登記的作業不受保護，見「[決定何時可以套用更新](updates.md#決定何時可以套用更新)」。不產生 `MainWindow.xaml`，主視窗由入口的預設視窗提供。
- `Services` 內的 `AppSettings` 與 `AppPreferences`，以 `settings.json` 保存關閉行為與啟動時最小化，並讀寫開機自動啟動。
- `wwwroot\index.html` 與 `css\app.css`。
- `Components` 內的根元件、`MainLayout`（`AppLayout` 與導覽）和三個頁面。首頁放自己的功能；設定頁含外觀、關閉行為、開機自動啟動與更新四個區塊；關於頁含版本與記錄資料夾。
- `DesktopApp.IsUserDataDirectoryRedirected` 為 `true`（UI 測試導向資料目錄）時，設定頁停用開機自動啟動區塊並說明原因，不寫入登錄。

範本引用的 DesktopKit 套件需要能從 NuGet 來源還原。

### 發佈為 MSIX

範本內含 MSIX 打包所需的 `Packaging\AppxManifest.xml`、圖示資產與 `Msix.targets`。在 `dotnet publish` 加上 `-p:GenerateMsix=true`，發佈完成後會把輸出組成 `.msix` 套件。需要已安裝 Windows SDK（提供 `makeappx.exe`，簽署時另需 `signtool.exe`）。

```powershell
dotnet publish -c Release -r win-x64 -p:SelfContained=true -p:GenerateMsix=true -p:Version=1.2.3
```

| 屬性 | 預設 | 說明 |
| --- | --- | --- |
| `GenerateMsix` | 未設定 | 為 `true` 時才打包，未設定時發佈行為不變 |
| `Version` | `1.0.0` | 套件版本，最多四段數字，不接受預發行尾碼。送交 Microsoft Store 時第一段不可為 0 |
| `MsixVersion` | 由 `Version` 補齊為四段 | 直接指定套件版本，必須是四段數字（例如 `1.2.3.0`）；指定時不檢查 `Version`，專案版本含預發行尾碼時以這個屬性指定套件版本 |
| `MsixIdentityName`、`MsixPublisherDisplayName`、`MsixDisplayName` | 組件名稱 | 寫入 manifest 的套件識別、發行者顯示與應用程式顯示名稱，送交 Store 時以合作夥伴中心提供的值指定 |
| `MsixPublisher` | `CN=` 加組件名稱 | 寫入 manifest 的發行者，送交 Store 時以合作夥伴中心提供的值指定 |
| `MsixLanguages` | 未設定（manifest 內的 `en-us`） | 以分號分隔的語言標記，例如 `zh-Hant;en-us`，依序寫入 manifest 的 `Resources`。命令列指定時分號寫成 `%3B`。格式不合法、重複，或 manifest 範本沒有 `<Resource Language="en-us" />` 時發佈失敗 |
| `MsixConsoleProject` | 未設定 | 一併打包的主控台專案路徑，相對於主專案目錄或絕對路徑，見「[附帶主控台程式](#附帶主控台程式)」。未指定時 `MsixConsoleAlias` 與 `MsixConsoleRuntime` 不生效 |
| `MsixConsoleAlias` | 主控台專案的組件名稱 | 安裝後啟動主控台程式的指令名稱，可含或省略 `.exe` |
| `MsixConsoleRuntime` | `Shared` | `Shared` 或 `Separate` |
| `MsixOutputDirectory` | `bin\<組態>\<TFM>\win-x64\msix\` | `.msix` 的輸出資料夾，可為相對（以專案目錄為基準）或絕對路徑，結尾的分隔字元可省略 |
| `MsixCertificatePath`、`MsixCertificatePassword` | 未設定 | 指定時以該憑證簽署套件，未指定時不簽署。密碼經環境變數傳給 `signtool`，簽署命令不寫入建置日誌；密碼不可含雙引號，也不可以反斜線結尾 |
| `MakeAppxPath`、`SignToolPath` | 在 Windows SDK 的 `bin\10.*\x64` 內搜尋，取目錄名稱排序最後的一份；版本目錄的位數不同時，排序最後的不一定是最新版本 | 找不到工具時指定完整路徑 |

以 `-p:MsixCertificatePassword=...` 傳入的密碼仍會出現在處理序的命令列，詳細度設為 `diag` 時也會出現在日誌。CI 建議把密碼放在環境變數 `MsixCertificatePassword`（MSBuild 會把環境變數讀成屬性），並避免使用 `diag` 詳細度。二進位記錄（`-bl`）會保存建置屬性，含密碼，簽署時不要產生二進位記錄，或不要把它當成建置成品公開。

專案範本產生專案時，可以 `--MsixIdentityName`、`--MsixPublisher` 與 `--MsixPublisherDisplayName` 指定同名屬性的值（見「[專案範本](#專案範本)」），之後仍可在專案檔以上表的屬性覆寫。

在專案檔指定多個語言的寫法如下。

```xml
<PropertyGroup>
  <MsixLanguages>zh-Hant;en-us</MsixLanguages>
</PropertyGroup>
```

更新 DesktopKit 套件不會改動已產生的專案。以舊版範本產生的專案，專案檔的 `MsixIdentityName`、`MsixPublisher` 與 `MsixPublisherDisplayName` 可能不會生效，也沒有 `MsixLanguages`、`MsixConsoleProject`、`MsixConsoleAlias` 與 `MsixConsoleRuntime`。以新版範本的 `Packaging\Msix.targets` 取代專案內的同名檔案即可。

打包後的 App 具有套件身分，更新改由 Microsoft Store 負責（見「[軟體更新](updates.md#msix-版由-microsoft-store-更新)」），資料目錄改放在套件的 `LocalCache`（見「[設定儲存、記錄與機密保護](storage-and-security.md#原子設定儲存與資料目錄)」），開機自動啟動改用 StartupTask（見「[開機自動啟動、啟動時最小化與工作目錄](system-services.md#開機自動啟動啟動時最小化與工作目錄)」）。

#### 附帶主控台程式

MSIX 可以一併打包一個主控台專案，安裝後以指令名稱啟動。主控台程式可讀寫標準輸入與輸出，並具有套件身分。在主程式的專案檔指定即可。

```xml
<PropertyGroup>
  <MsixConsoleProject>..\MyApp.Cli\MyApp.Cli.csproj</MsixConsoleProject>
  <MsixConsoleAlias>myapp</MsixConsoleAlias>
</PropertyGroup>
```

- 主控台專案的 `OutputType` 為 `Exe`，放在主程式專案資料夾之外，目標框架的 .NET 版本與主程式相同。它以主程式的 `Configuration`、`RuntimeIdentifier` 與 `SelfContained` 發佈。
- 主控台程式在開始功能表沒有項目。安裝後在終端機輸入指令名稱（上例為 `myapp`）啟動。一個套件只能附帶一個主控台程式與一個指令名稱。
- 指令名稱含 `.exe` 最多 256 個字元，不可包含 `< > : " / \ | ? *`。manifest 範本必須恰好有一個 `</Extensions>`。
- 主控台程式需要查詢 Store 授權時參考 `CloudyWing.DesktopKit.Store`，專案的目標框架須為 `net10.0-windows10.0.17763.0` 或更高的 Windows 版本，見「[系統服務](system-services.md#store-授權)」。Store 查詢尚未用真實 Store 驗證。
- 需要透過重新導向傳遞中文時，由主控台程式把 `Console.InputEncoding` 與 `Console.OutputEncoding` 設為 UTF-8。

兩種配置的差異如下。

| `MsixConsoleRuntime` | 檔案位置 | 套件大小 | 適用情況 |
| --- | --- | --- | --- |
| `Shared` | 與主程式同一資料夾，共用執行環境 | 只多出主控台程式本身的檔案 | 兩個專案的套件版本一致 |
| `Separate` | `Console\` 子資料夾，自帶一份執行環境 | 自含式發佈時另多一份執行環境 | 兩個專案需要不同版本的套件 |

兩種配置都會比對主控台檔案在套件內的路徑。主程式的發佈輸出在同一路徑已有檔案時，內容相同保留一份，內容不同則發佈失敗並列出檔名。

`Shared` 配置下，比對範圍是兩份輸出的同名檔案，只有 Windows Desktop 執行環境提供的檔案例外，保留主程式的版本。發佈失敗的常見原因是兩個專案引用不同版本的套件、目標的 .NET 版本不同，或只有一方啟用 ReadyToRun 或裁剪。對齊兩個專案的設定，或改用 `Separate`。

`Separate` 配置下，只有主程式自己發佈到 `Console\` 子資料夾的檔案會與主控台程式衝突，此時移除該檔案或改放到其他路徑。

## 啟動流程組裝

`CloudyWing.DesktopKit.Hosting` 的 `DesktopApp` 把其他文章說明的啟動與關閉步驟依固定順序串起來。App 只需要在 `App` 建構函式呼叫 `DesktopApp.Attach`，並提供自己的服務註冊與差異設定，不必自行覆寫 `OnStartup` 與 `OnExit`。`App.xaml` 不設定 `StartupUri`，`ShutdownMode` 建議設為 `OnMainWindowClose`。

```csharp
using System.Windows;
using CloudyWing.DesktopKit.Hosting;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Updates;
using CloudyWing.DesktopKit.Wpf;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MudBlazor.Services;

public partial class App : Application {
    public App() {
        DesktopAppOptions options = new() {
            AppId = "MyApp",                                  // 單一執行個體名稱的預設值，資料目錄預設為 MyApp.Data
            DisplayName = "我的 App",                          // 主視窗標題、系統匣提示與關閉流程提示框標題的預設值
            RootComponentType = typeof(Components.Routes.App),
            ConfigureHost = ConfigureServices
        };

        options.MainWindow.CloseController.Configure = (close, _) => {
            close.BehaviorProvider = () => CloseBehavior.Exit;
        };

        DesktopApp.Attach(this, options);
    }

    private void ConfigureServices(HostApplicationBuilder builder, DesktopApp desktop) {
        builder.Services.AddMudServices();
        builder.Services.AddDesktopKitMudBlazor();
        builder.Services.AddDesktopKitUpdates("https://github.com/your-name/your-app");
    }
}
```

`Attach` 必須在 `App` 建構函式呼叫，Velopack 才能在任何 UI 初始化之前執行。同一個 `Application` 呼叫第二次、`AppId` 為空白或含檔名不允許的字元，或 `RootComponentType` 不是 `IComponent` 時擲出例外。單一執行個體步驟啟用且沒有設定 `Configure` 與 `Replacement` 時，`AppId` 只能包含英數字、點、連字號與底線，含空白或中文會在 `Attach` 擲出 `ArgumentException`；`AppId` 與 `StorageAppName` 作為使用者資料目錄名稱時，不可含檔名不允許的字元、不可為 `.`、`..`，也不可以點或空白結尾。`Velopack.StartupRegistrationValueName` 有值時不可為空白，也不可含反斜線或控制字元。

`DesktopApp` 本身註冊為服務，Razor 元件可以注入，用它的 `Services`、`MainWindow`、`Tray`、`CloseController`、`SingleInstance`、`IsUserDataDirectoryRedirected`、`IsStartupMarkerEnabled`、`PackageIdentity`、`IsStartupTaskActivation` 與 `RenderFailureRestartTrigger`。`Arguments` 不含入口保留的重啟參數，`RenderFailureRestartTrigger` 的用法見「[繪圖執行緒失效後換新程序](wpf-host.md#繪圖執行緒失效後換新程序)」。

`Attach` 依「[介面文字語系](localization.md#介面文字語系)」的優先順序決定介面語系，選定的語系在建立任何 DesktopKit 選項與元件之前，設為 `CurrentUICulture` 與 `DefaultThreadCurrentUICulture`，介面文字因此從第一個提示起就採用該語系。使用者從未選擇語言且 `UICulture` 為 `null` 時不變動，沿用 Windows 的顯示語言。它不影響 `CurrentCulture`，日期與數字格式維持系統設定。

啟動時的步驟順序固定如下。表中「選項」欄列出的步驟選項多半提供 `IsEnabled`（預設 `true`）、`Configure`（取得該步驟的選項物件，在入口設定預設值之後呼叫）與 `Replacement`（取代整個步驟），實際提供的成員以各選項類別為準；建立與啟動 Generic Host 不能關閉，以 `ConfigureHost` 調整。

| 順序 | 步驟 | 預設行為 | 選項 |
| --- | --- | --- | --- |
| 1 | Velopack | 以 `Attach` 呼叫 `VelopackApp`，關閉啟動時自動套用；以 MSIX 套件身分執行時略過 | `Velopack` |
| 2 | WebView2 Runtime 檢查 | 找不到 Runtime 時停止啟動，見「[WPF 宿主與外部連結](wpf-host.md#wpf-宿主與外部連結)」 | `WebView2Runtime` |
| 3 | 工作目錄修正 | 預設關閉，見「[開機自動啟動、啟動時最小化與工作目錄](system-services.md#開機自動啟動啟動時最小化與工作目錄)」 | `WorkingDirectory` |
| 4 | 等待前一程序 | 由繪圖執行緒失效重新啟動的新程序，等失效程序結束後才繼續，見「[繪圖執行緒失效後換新程序](wpf-host.md#繪圖執行緒失效後換新程序)」 | `RenderFailureRecovery` |
| 5 | 單一執行個體 | 第二個執行個體通知第一個後結束，見「[單一執行個體](wpf-host.md#單一執行個體)」 | `SingleInstance` |
| 6 | 啟動失敗處理 | 包住 `OnBeforeServices` 到初次顯示的步驟，失敗或逾時時顯示訊息並結束 | `StartupGuard` |
| 7 | 建立 Generic Host | 見下方 Generic Host | `ConfigureHost`、`StorageAppName`、`ConfigureDataDirectory`、`ConfigureWpf` |
| 8 | 全域未處理例外攔截 | 見「[全域未處理例外](wpf-host.md#全域未處理例外)」 | `ExceptionHandler` |
| 9 | 啟動 Generic Host | 啟動 `IHostedService`，受 `StartupGuard` 的逾時約束 | 無 |
| 10 | 主視窗與宿主 | 預設視窗（1000 x 720，最小 760 x 560）、BlazorWebView、系統匣、關閉流程、標題列跟隨主題 | `MainWindow`、`HostPage` |
| 11 | 視窗位置還原 | 見「[視窗位置與大小記憶](system-services.md#視窗位置與大小記憶)」 | `WindowPlacement` |
| 12 | 初次顯示 | 依命令列參數 `--start-minimized` 或開機啟動的設定顯示視窗，見「[開機自動啟動、啟動時最小化與工作目錄](system-services.md#開機自動啟動啟動時最小化與工作目錄)」 | `InitialPresentation` |
| 13 | 繪圖失效監看 | 監看 UI 執行緒是否停止回應，見「[繪圖執行緒失效後換新程序](wpf-host.md#繪圖執行緒失效後換新程序)」 | `RenderFailureRecovery` |
| 14 | 啟用要求 | 第二個執行個體的要求還原視窗，並觸發 `DesktopApp.ActivationRequested` | `Activation` |
| 15 | 更新服務啟動 | 預設關閉。開啟時在 `OnStarted` 完成後啟動更新服務，見「[隱藏啟動時檢查更新](updates.md#隱藏啟動時檢查更新)」 | `StartUpdateServiceOnStartup` |

步驟 6 攔到失敗或逾時時，一律顯示錯誤對話框並以設定的結束碼（預設 `1`）結束，但記錄要等步驟 7 建立 Generic Host 之後才有 provider 可寫。因此 `OnBeforeServices` 與建立 Generic Host 本身發生的失敗只顯示對話框，不會寫入記錄；步驟 8 之後（全域未處理例外攔截、啟動 Generic Host、建立主視窗、視窗位置還原、`OnMainWindowCreated` 與初次顯示）發生的失敗才會寫入服務容器的記錄器，且服務容器沒有註冊任何記錄 provider 時同樣不會留下檔案。

預設視窗的標題、尺寸、圖示與第一次顯示的位置由 `MainWindow` 設定，使用 `Factory` 時這些選項不套用，由 App 在自己的視窗設定。

```csharp
options.MainWindow.IconUri = new Uri("pack://application:,,,/Assets/app.ico");
options.MainWindow.StartupLocation = WindowStartupLocation.CenterScreen;
```

- `IconUri` 指向建置動作為 `Resource` 的圖示，也接受 `/Assets/app.ico` 這類相對 URI，不支援網路位址。載入失敗時記錄警告，以預設圖示繼續啟動。系統匣圖示在 `MainWindow.Tray.Configure` 以 `TrayIconOptions.IconUri` 另外指定。
- `StartupLocation` 預設為 `Manual`，由系統決定位置。要置中時使用 `CenterScreen`；預設視窗沒有設定 owner，不應使用 `CenterOwner`。有可套用的記憶位置時以記憶的位置為準，見「[視窗位置與大小記憶](system-services.md#視窗位置與大小記憶)」。

`MainWindow.Factory` 可換成自己的視窗，視窗的 `Content` 為 `null` 時入口放入 `Grid`，為 `Panel` 時 WebView 放進該 `Panel`，其他型別擲出 `InvalidOperationException`。`MainWindow.ConfigureWebView` 調整 `WebViewHostOptions`，`MainWindow.Tray` 與 `MainWindow.CloseController` 各自可關閉或設定。`DesktopApp.ActivationRequested` 在 UI 執行緒觸發，App 用它處理第二個執行個體帶來的命令列參數，參數使用前必須驗證，見「[單一執行個體](wpf-host.md#單一執行個體)」。

四個掛鉤放在固定位置，`OnStarted` 擲出的例外交給全域未處理例外攔截。

| 掛鉤 | 時點 |
| --- | --- |
| `OnBeforeServices` | 啟動失敗處理之內、建立 Generic Host 之前，可取得啟動逾時的取消權杖 |
| `OnMainWindowCreated` | 主視窗與宿主建立之後、視窗位置還原之前，適合載入設定 |
| `OnStarted` | 啟用要求步驟完成之後、更新服務啟動之前 |
| `OnExiting` | 關閉時，Generic Host 停止之後、釋放視窗資源之前，適合釋放 App 自建的視窗層資源 |

關閉時依下列順序執行，每一步的例外只記錄，不中斷後續步驟，未建立的物件略過。

1. 停止繪圖失效監看。
2. 取得 `IUpdateService`（釋放服務容器之後無法再解析）。
3. 停止 Generic Host，`IHostedService` 於此停止。
4. 釋放全域未處理例外攔截器。
5. 呼叫 `OnExiting`。
6. 釋放視窗資源，依序為位置追蹤、標題列、關閉流程、系統匣與 BlazorWebView。
7. 釋放 Generic Host 與服務容器。
8. 釋放單一執行個體。
9. 套用更新（`ApplyUpdateOnExit` 為 `true` 且服務已註冊時），固定為最後一步，見「[關閉時套用](updates.md#關閉時套用)」。

Generic Host 由入口建立，沒有預設的設定來源、記錄提供者與命令列參數解析，行為與直接建立 `ServiceCollection` 相同，需要的記錄提供者在 `ConfigureHost` 內註冊。內容根目錄為程式所在目錄，不受開機自動啟動時工作目錄的影響。

- 入口先註冊 `UserDataDirectory`、`AtomicFileStore`、`AddDesktopKitWpf`、`IPackageIdentity` 與 `IUICultureService`，之後才呼叫 `ConfigureHost`。資料目錄的 App 名稱由 `StorageAppName`（未設定時為 `AppId`）與 `ConfigureDataDirectory` 決定，在 `ConfigureHost` 內再呼叫 `AddDesktopKitStorage` 不會生效。`AddDesktopKitWpf` 可以重複呼叫，不影響結果。
- 背景服務（`BackgroundService`）擲出未處理例外時，預設只記錄，App 繼續執行。需要讓 App 結束時，在 `ConfigureHost` 內把 `HostOptions.BackgroundServiceExceptionBehavior` 設為 `StopHost`，入口收到 Generic Host 的停止通知後會要求結束程式。
- 關閉時等待背景服務停止的時間預設為 5 秒，可在 `ConfigureHost` 內調整 `HostOptions.ShutdownTimeout`，超過時間時入口繼續後續的釋放步驟。
- `AddDesktopKitFileLogger` 要求完整的記錄檔路徑，入口不改動記錄器，記錄檔位置由 App 決定。

入口支援兩個測試用的環境變數，供 UI 測試使用，見「[桌面 UI 測試支援](testing.md#桌面-ui-測試支援)」。值必須是完整路徑，空白或相對路徑時該功能不啟用，相對路徑另外記錄警告。變數名稱可由 `DesktopAppOptions.TestSupport` 改掉，常數定義在 `CloudyWing.DesktopKit.Core.DesktopKitEnvironmentVariables`。

| 環境變數 | 作用 |
| --- | --- |
| `DESKTOPKIT_USER_DATA_DIRECTORY` | 把使用者資料目錄導向到指定位置，語意見「[原子設定儲存與資料目錄](storage-and-security.md#原子設定儲存與資料目錄)」 |
| `DESKTOPKIT_STARTUP_MARKER` | 啟動後第一次畫面繪製完成時，在指定路徑寫入一個 JSON 標記檔，每個處理序只寫一次，WebView 重建不會再寫 |

標記檔內容含 `schema`（`desktopkit.startup-marker.v1`）、`processId`、`rootComponent`（根元件型別全名）與 `writtenAtUtc`。標記代表根元件已完成第一次繪製，不代表畫面像素已經繪出，需要確認畫面時另外截圖。寫入失敗時只記錄警告，App 照常執行。啟用標記時，入口另在初次顯示完成後於同一位置寫入檔名加上 `.presented` 的檔案，供 `DesktopAppSession.LaunchMinimized` 判斷 App 是否以最小化啟動，內容不屬公開格式。

## 註冊服務

```csharp
ServiceCollection services = new();
services.AddLogging();
services.AddWpfBlazorWebView();
services.AddMudServices();

// 資料目錄預設為 %LocalAppData%\MyApp.Data，第一次寫入時才建立。
services.AddDesktopKitStorage("MyApp");

// App 先註冊的注入點優先於套件的預設實作。
services.AddSingleton<IThemePreferenceStore, FileThemePreferenceStore>();
services.AddSingleton<IUpdatePreferenceStore, FileUpdatePreferenceStore>();
services.AddSingleton<IUpdateApplyGate, ExportApplyGate>();
services.AddSingleton<IUpdateApplyHook, SaveStateHook>();

services.AddDesktopKitMudBlazor();   // 同時註冊確認對話框服務 IPromptService
services.AddDesktopKitUpdates("https://github.com/your-name/your-app", options => {
    options.IsPeriodicCheckEnabled = true;   // 定時檢查，預設關閉
    options.ApplyUpdateOnExit = true;        // 關閉時套用，預設關閉
});
```

使用 `CloudyWing.DesktopKit.Wpf` 的 App 改呼叫 `services.AddDesktopKitWpf()` 取代 `services.AddWpfBlazorWebView()`，見「[WPF 宿主與外部連結](wpf-host.md#wpf-宿主與外部連結)」。

使用 `DesktopApp` 時，服務在 `DesktopAppOptions.ConfigureHost` 內註冊。入口已經註冊 `AddDesktopKitStorage`（資料目錄為 `<StorageAppName>.Data`，未設定 `StorageAppName` 時以 `AppId` 代入）與 `AddDesktopKitWpf`，App 不必再呼叫這兩個方法，也不必自行建立 `ServiceCollection`。

`AddDesktopKitUpdates` 的第一個參數是 GitHub 儲存庫網址，必須是不含帳號密碼的 HTTPS 網址。`IUpdateService` 與 `ThemeService` 都是 singleton，WebView 重建後元件重新建立時狀態會延續。

`AddDesktopKitStorage` 註冊 `UserDataDirectory` 與 `AtomicFileStore`，註冊與解析時不做任何檔案操作。`FileThemePreferenceStore` 與 `FileUpdatePreferenceStore` 把偏好存成資料目錄內的 `theme.json` 與 `updates.json`（見「[儲存偏好](updates.md#儲存偏好)」）。`AddDesktopKitMudBlazor` 同時註冊 `IPromptService` 與 `IPromptPresenterRegistry`（見「[確認對話框與 Snackbar](prompts-and-errors.md#確認對話框與-snackbar)」）。`PageErrorBoundary` 以 `ILogger` 記錄例外，因此 App 需要呼叫 `AddLogging`。

## 放入元件

在 `_Imports.razor` 加入元件所在的命名空間：

```razor
@using global::MudBlazor
@using CloudyWing.DesktopKit.Core
@using CloudyWing.DesktopKit.MudBlazor
@using CloudyWing.DesktopKit.Updates
@using CloudyWing.DesktopKit.Updates.MudBlazor
```

根元件 `App.razor`，`AppShell` 放在 `DesktopKitThemeProvider` 內，彈出層才會套用主題色：

```razor
<DesktopKitThemeProvider SecondaryLight="#b02121" SecondaryDark="#f97316" UseTraditionalChineseFonts="true">
    <AppShell AppAssembly="@typeof(App).Assembly" DefaultLayout="@typeof(MainLayout)">
        <NotFound>
            <MudAlert Severity="Severity.Info" Variant="Variant.Outlined">找不到這個頁面。</MudAlert>
        </NotFound>
    </AppShell>
</DesktopKitThemeProvider>
```

版面 `MainLayout.razor` 以 `AppLayout` 取得 AppBar、側邊導覽與內容區，更新提示放在 `UpdateIndicator`，啟動觸發在 `AppLayout` 之外：

```razor
@inherits LayoutComponentBase
@inject IUpdateService UpdateService

<AppLayout Title="我的 App" NavItems="@navItems"
           Version="@UpdateService.State.CurrentVersion" AboutHref="/about">
    <UpdateIndicator>
        <UpdateReadyIndicator Href="/settings" />
    </UpdateIndicator>
    <ChildContent>
        @Body
    </ChildContent>
</AppLayout>
<UpdateStartup />

@code {
    private static readonly IReadOnlyList<AppNavItem> navItems = [
        new AppNavItem { Text = "設定", Href = "/settings", Icon = Icons.Material.Filled.Settings },
        new AppNavItem { Text = "關於", Href = "/about", Icon = Icons.Material.Filled.Info }
    ];
}
```

設定頁（例如 `Settings.razor`，路由為 `/settings`）：

```razor
@page "/settings"

<MudStack Spacing="4" Class="page-stack">
    <PageHeading Title="設定" Description="調整外觀與軟體更新偏好。" />
    <AppearanceSettingsSection />
    <UpdateSettingsPanel />
</MudStack>
```

## 引用基底 CSS

在 `wwwroot/index.html` 引用套件 CSS，放在 `MudBlazor.min.css` 之後、App 自己的 CSS 之前。完整的引用順序如下，`<body>` 結尾另需載入 BlazorWebView 與 MudBlazor 的 script：

```html
<head>
    <base href="/" />
    <link rel="stylesheet" href="_content/MudBlazor/MudBlazor.min.css" />
    <link rel="stylesheet" href="_content/CloudyWing.DesktopKit.MudBlazor/desktopkit.css" />
    <link rel="stylesheet" href="css/app.css" />
</head>
<body>
    <div id="app"></div>
    <script src="_framework/blazor.webview.js"></script>
    <script src="_content/MudBlazor/MudBlazor.min.js"></script>
</body>
```

套件 CSS 提供下列規則：

- 版面 class：`.app-layout`、`.main-content`、`.page-container`、`.page-stack`、`.page-heading`、`.content-card` 與 `.navigation-menu`，`AppLayout`、`PageHeading` 與各設定區塊使用它們。元件專用的 class 以 `dk-` 開頭。
- 最小點擊區：按鈕、圖示按鈕與導覽連結的最小高度為 44px，按鈕的最小寬度為 44px。日期選擇器的日期、可關閉標籤的關閉鈕、開關的圓鈕與輸入欄位的清除鈕沿用 MudBlazor 的尺寸。
- 導覽圖示色：依 `DesktopKitThemeProvider` 輸出的淺色或深色外層切換，`AppLayout` 需放在 `DesktopKitThemeProvider` 內。
- `#blazor-error-ui`：預設隱藏，顯示時固定在畫面底部，背景使用主題的錯誤色。標記由 App 放置，見「[`#blazor-error-ui` 與 CSP 範本](prompts-and-errors.md#blazor-error-ui-與-csp-範本)」。
- 一般連結使用主色並加底線，外部連結（`http://`、`https://` 或 `target="_blank"`）另加外開圖示。含 `mud-` 類別的連結與按鈕不受影響。

需要調整外觀時，在 App 的 CSS 以相同或更高優先序的選擇器覆寫，例如 `.content-card { padding: 1rem; }`。
