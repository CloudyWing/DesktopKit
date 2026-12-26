---
status: accepted
date: 2026-12-02
partially-superseded-by: 0009
---

# ADR-0001：套件目標框架與相依邊界

## Context

DesktopKit 的套件要讓 Windows SDK 目標版本不同的桌面 App 都能引用，其中包含 `net10.0-windows10.0.17763.0` 與 `net10.0-windows10.0.19041.0` 兩種。只需要更新功能的 App，不應因此被綁定 Blazor 或 MudBlazor 的版本。當時的來源為第一批需求摘要的套件拆分表與第一批設計文件的技術選型章節。

## Decision

三個套件的目標框架都是 `net10.0`，`CloudyWing.DesktopKit.Updates` 不參考 Blazor、MudBlazor 與 WPF，Windows 專屬的相依留給之後的 `CloudyWing.DesktopKit.Wpf`。Velopack 1.2.161 的 `net10.0` 目標沒有其他相依套件，因此不需要 Windows 專屬目標框架，兩種 SDK 版本的 App 都能引用。

- 改用 `net10.0-windows10.0.19041.0`：目標版本為 17763 的 App 無法引用。
- 同時建置 17763 與 19041 兩個 Windows 目標框架：本批沒有用到 Windows 專屬 API，只會多出打包目標。
- 合併成單一套件：只用更新功能的 App 會被綁定 MudBlazor 版本。

## Consequences

日後若在 `CloudyWing.DesktopKit.Updates` 加入 WPF 或 Blazor 相依，或改成 Windows 專屬目標框架，會讓較低 SDK 版本或不使用 Blazor 的 App 無法引用；需要這類相依的功能放到另一個套件。`tests/DesktopKit.Tests/Architecture/PackageBoundaryTests.cs` 與 `build/Test-PackageDependencies.ps1` 負責檢查這條邊界。
