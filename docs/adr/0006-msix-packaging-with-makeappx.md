---
status: accepted
date: 2026-12-16
---

# ADR-0006：MSIX 版以 dotnet publish 加 MakeAppx 打包

## Context

DesktopKit 的範本與範例 App 除了 Velopack 版，也要能產出上架 Microsoft Store 的 MSIX 版，而且只用 `dotnet` CLI 就能產出，CI 可以執行，不依賴 Visual Studio。當時的來源為 desktop-kit-store-undo-culture 線的需求摘要（範本只用 `dotnet` CLI 產出 MSIX）與設計文件的技術選型表，經使用者同意後建立。

## Decision

`dotnet publish` 產出自封式輸出後，由範本內的 MSBuild target 呼叫 Windows SDK 的 `MakeAppx.exe pack` 打包，manifest 是範本內手寫的檔案，MakeAppx 位置可由屬性覆寫。這個做法只需要 .NET SDK 與 Windows SDK，不新增建置相依。

- Windows Application Packaging Project（`.wapproj`）：需要 Visual Studio 的 DesktopBridge targets，只用 `dotnet` CLI 無法建置。
- 單一專案 MSIX（`EnableMsixTooling`）：以 WinUI 3 與 Windows App SDK 為對象，WPF 不適用。
- 以 `Microsoft.Windows.SDK.BuildTools` NuGet 取得 MakeAppx：新增建置相依。

## Consequences

manifest 由範本維護，App 要自行同步其中的識別、版本與資產；`.msixupload` 與 Partner Center 上架流程不在範本內。在範本或範例加入 `.wapproj` 或 `EnableMsixTooling`，會讓 MSIX 只能用 Visual Studio 建置，CI 的範本 MSIX 打包檢查也會失效。
