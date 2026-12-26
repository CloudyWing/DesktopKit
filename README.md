# CloudyWing.DesktopKit

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](./LICENSE.md)

此專案整理自我幾個桌面 App 共用的程式碼，較不熟悉的部分借助 AI 討論後補上，依自身需求維護，可能一加功能就是破壞性變更的大改版，不特別建議其他人直接相依。

DesktopKit 是 WPF Blazor Hybrid 桌面 App 的共用套件，適用以 BlazorWebView 承載、介面採用 MudBlazor 的 App，涵蓋軟體更新、設定儲存、對話框與錯誤畫面、App 外殼、WPF 宿主、Windows 系統服務、啟動流程組裝、專案範本與測試支援，讓多個 App 不必各自維護相同的程式碼。

## 套件內容

| 套件 | 內容 |
| --- | --- |
| `CloudyWing.DesktopKit.Core` | 設定儲存、資料目錄、記錄、忙碌狀態協調、原生服務介面、可復原檔案操作與執行期切換介面語言，不依賴 Blazor 與 WPF |
| `CloudyWing.DesktopKit.Security` | 以 Windows DPAPI 保護位元組與字串 |
| `CloudyWing.DesktopKit.Updates` | Velopack 包裝與更新狀態機，不依賴 Blazor 與 WPF |
| `CloudyWing.DesktopKit.MudBlazor` | 主題、App 外殼、版面骨架、設定區塊、檔案拖放區、對話框與錯誤畫面元件 |
| `CloudyWing.DesktopKit.Updates.MudBlazor` | 更新設定面板與 AppBar 更新提示 |
| `CloudyWing.DesktopKit.Store` | 不依賴 WPF 的 MSIX 套件身分偵測與 Store 授權、商品查詢（尚未用真實 Store 驗證），主控台程式也可以使用 |
| `CloudyWing.DesktopKit.Wpf` | BlazorWebView 宿主（含檔案拖放與自動補畫）、單一執行個體、系統匣、關閉流程，以及含 MSIX StartupTask、資源回收筒與 Store 授權的 Windows 系統服務實作 |
| `CloudyWing.DesktopKit.Hosting` | 啟動與關閉流程的組裝入口 `DesktopApp` |
| `CloudyWing.DesktopKit.Testing.Components` | bUnit 元件測試支援 |
| `CloudyWing.DesktopKit.Testing.Desktop` | FlaUI 桌面 UI 測試支援 |
| `CloudyWing.DesktopKit.Templates` | `dotnet new` 專案範本 `desktopkit-wpf` |

各套件的完整功能、目標框架與平台限制見[文件站首頁](https://cloudywing.github.io/DesktopKit/)。

## Installation

以 `DesktopApp` 組裝啟動流程的 App 安裝 `CloudyWing.DesktopKit.Hosting` 與 `CloudyWing.DesktopKit.Updates.MudBlazor`，其他套件依需要加入：

```bash
dotnet add package CloudyWing.DesktopKit.Hosting
dotnet add package CloudyWing.DesktopKit.Updates.MudBlazor
```

各套件帶入的相依與選用方式見[入門指南](./docs/articles/getting-started.md#安裝)。

## Quick Start

以專案範本產生 App：

```bash
dotnet new install CloudyWing.DesktopKit.Templates
dotnet new desktopkit-wpf -n MyApp --DisplayName "我的 App" --UpdateRepositoryUrl https://github.com/your-name/your-app
```

既有 App 以 `DesktopApp.Attach` 接入、註冊服務與放置元件的方式見[入門指南](./docs/articles/getting-started.md)。

## Documentation

完整文件：<https://cloudywing.github.io/DesktopKit/>

- [入門指南](./docs/articles/getting-started.md)
- [軟體更新](./docs/articles/updates.md)
- [設定儲存、記錄與機密保護](./docs/articles/storage-and-security.md)
- [對話框、通知與錯誤畫面](./docs/articles/prompts-and-errors.md)
- [外殼、設定區塊與關於頁](./docs/articles/shell-and-components.md)
- [WPF 宿主](./docs/articles/wpf-host.md)
- [系統服務](./docs/articles/system-services.md)
- [忙碌狀態與作業進度](./docs/articles/busy-and-operations.md)
- [介面文字語系](./docs/articles/localization.md)
- [測試支援](./docs/articles/testing.md)
- 範例宿主：[`samples/DesktopKit.Sample`](./samples/DesktopKit.Sample/)
- 設計決策：[`docs/adr`](./docs/adr/)
- 變更紀錄：[CHANGELOG.md](./CHANGELOG.md)

## License

本專案採用 [MIT License](./LICENSE.md)。
