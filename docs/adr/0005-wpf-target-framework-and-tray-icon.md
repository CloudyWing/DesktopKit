---
status: accepted
date: 2026-12-05
---

# ADR-0005：Wpf 套件以 17763 為目標框架，系統匣以內部 NotifyIcon 實作

## Context

`CloudyWing.DesktopKit.Wpf` 要同時給 Windows 10.0.17763 與 10.0.19041 的 App 引用，並提供系統匣圖示。ADR-0001 把 Windows 專屬相依留給這個套件，但沒有決定它本身的目標框架與系統匣實作。當時的來源為第三批設計文件的選型表，本 ADR 為補記，經使用者確認後建立。

## Decision

`Wpf` 只以 `net10.0-windows10.0.17763.0` 為目標框架，因為 Windows 專屬目標框架的套件可被平台版本相同或更高的專案引用，取兩個 App 的下限即可同時支援。系統匣使用共用框架內的 WinForms `NotifyIcon`，WinForms 型別只出現在一個內部配接器，公開 API 不暴露，也不拆成獨立套件。

- 改為 `net10.0-windows10.0.19041.0`：17763 的 App 無法引用。
- 多目標 17763 與 19041：兩個版本沒有 API 差異，只增加打包複雜度。
- 無版本的 `net10.0-windows`：建置輸出缺少 WebView2 需要的 Windows SDK 投影組件。
- 系統匣拆成獨立套件：多一個套件與發佈設定，且關閉流程的縮到系統匣需要跨套件接縫。
- 第三方系統匣套件或自行 P/Invoke `Shell_NotifyIcon`：前者新增相依與授權，後者實作與維護成本較高。

## Consequences

日後若為了使用較新的 Windows API 把 `Wpf` 的目標框架升到 19041，17763 的 App 將無法引用；若在公開 API 暴露 `System.Drawing.Icon` 等 WinForms 型別，所有引用端都要處理 WinForms 型別與 WPF 型別的名稱衝突。套件相依的守護見 `tests/DesktopKit.Wpf.Tests` 的套件邊界測試與 `build/Test-PackageDependencies.ps1`。
