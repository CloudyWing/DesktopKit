---
status: accepted
date: 2026-12-25
---

# ADR-0009：Store 查詢放在不含 WPF 的獨立套件

## Context

主控台程式也要查詢 Store 授權與商品，但 Windows 專屬功能原本放在 Wpf 套件，主控台引用後會帶入 WPF。`CloudyWing.DesktopKit.Core` 依 ADR-0002 不含 Windows 專屬相依。

## Decision

Store 查詢與套件身分判定放在新套件 `CloudyWing.DesktopKit.Store`，`Wpf` 的既有型別保留並在內部委派。本決策取代 ADR-0002 中「需要 Windows 專屬相依的功能放在 `Security` 或 `Wpf`」的部分，以及 ADR-0001 中「Windows 專屬的相依留給 `CloudyWing.DesktopKit.Wpf`」的部分，兩份的其餘決定仍有效。

- `Core` 改為多目標：公開 API 清單須依目標框架分開，`Core` 也會含有 Windows 專屬相依。
- 把既有型別搬到新套件並轉送：型別全名不可變，不含 WPF 的套件會帶著 `CloudyWing.DesktopKit.Wpf` 命名空間。
- `Wpf` 改為多目標：NuGet 依目標框架選擇內容，無法區分 App 是否使用 WPF。

## Consequences

需要發佈與維護的套件多一個，`Wpf` 的使用者會自動還原它。把查詢服務併回 `Wpf`，或在 `Store` 加入 WPF 相依，會讓主控台程式再度帶入 WPF。
