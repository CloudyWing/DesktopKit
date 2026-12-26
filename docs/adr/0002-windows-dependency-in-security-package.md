---
status: accepted
date: 2026-12-03
partially-superseded-by: 0009
---

# ADR-0002：Windows 專屬相依獨立於 Security 套件

## Context

第二批新增的 DPAPI 機密保護需要 `System.Security.Cryptography.ProtectedData`，只能在 Windows 執行。同一批新增的 `CloudyWing.DesktopKit.Core` 會被 `CloudyWing.DesktopKit.Updates` 與 `CloudyWing.DesktopKit.MudBlazor` 引用。當時的來源為第二批設計文件的技術選型章節，以及使用者對該拆法的確認。

## Decision

DPAPI 放在獨立的 `CloudyWing.DesktopKit.Security` 套件，`Core` 不含 Windows 專屬相依，`Updates` 與 `MudBlazor` 不引用 `Security`。這樣只用更新或主題功能的 App 不會經由傳遞相依帶入 Windows 專屬 API。

- 把 DPAPI 放進 `Core`：所有引用 `Core` 的套件都會傳遞帶入 `ProtectedData`。
- 把 DPAPI 留給 `CloudyWing.DesktopKit.Wpf`：需要機密保護但不使用 WPF 宿主元件的 App 會被迫引用 WPF 套件。
- 由 `Core` 引用 `Updates` 與 `MudBlazor`，集中檔案型偏好儲存：反轉相依方向，`Core` 會被綁定 Velopack 與 MudBlazor。

## Consequences

日後若為了減少套件數把 `DpapiSecretProtector` 移進 `Core`，或在 `Core`、`Updates`、`MudBlazor` 加入 `ProtectedData` 相依，會讓只用更新或主題功能的 App 帶入 Windows 專屬 API；需要 Windows 專屬相依的功能放在 `Security` 或之後的 `Wpf` 套件。`tests/DesktopKit.Tests/Architecture/PackageBoundaryTests.cs` 與 `build/Test-PackageDependencies.ps1` 負責檢查這條邊界。
