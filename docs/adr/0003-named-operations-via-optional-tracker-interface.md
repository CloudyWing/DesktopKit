---
status: accepted
date: 2026-12-09
---

# ADR-0003：具名作業以選用介面 IOperationTracker 承載

## Context

第七批要在 AppBar 顯示進行中作業的名稱、進度與取消，但 `IBusyCoordinator` 只提供作業筆數，而且 App 可以自行註冊實作，測試中也有替身實作。當時的來源為第七批設計文件的技術選型章節「具名作業的承載方式」，以及使用者對該 ADR 候選的確認。

## Decision

新增選用介面 `IOperationTracker`，由 `BusyCoordinator` 實作，並以同一實例註冊；`IBusyCoordinator` 維持不變，App 自行註冊 `IBusyCoordinator` 時不會取得 `IOperationTracker`。這樣既有的自訂協調器與測試替身不需修改，具名作業只在使用內建協調器時提供。

- 擴充 `IBusyCoordinator`：所有自訂協調器與測試替身都必須實作作業清單與取消。
- 在 `BeginOperationAsync` 加上作業名稱的選用參數或多載：與既有的選用參數簽章形成公開 API 分析器警告與呼叫繫結模稜。

## Consequences

日後若為了讓自訂協調器也能顯示作業名稱，而把 `BeginTrackedOperationAsync`、`TryCancel` 等成員移進 `IBusyCoordinator`，會破壞所有自行實作 `IBusyCoordinator` 的 App。需要具名作業的元件應改為取得 `IOperationTracker`，不是每個 App 都註冊它，所以放在骨架內的元件取不到時要隱藏對應功能。註冊方式見 `src/DesktopKit.Core/CoreServiceCollectionExtensions.cs` 與[忙碌狀態與作業進度](../articles/busy-and-operations.md)。
