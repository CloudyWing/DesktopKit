---
status: accepted
date: 2026-12-09
---

# ADR-0004：啟動流程組裝入口以 Generic Host 建立服務容器

## Context

第八批新增的啟動流程組裝入口要替 App 建立服務容器。既有的 sample 與部分 App 直接以 `ServiceCollection` 建立容器，另有 App 以 Generic Host 執行背景服務並在啟動時套用逾時。當時的來源為第八批需求摘要「已確定的實作約束」，以及使用者在需求確認時對容器選項的選擇。

## Decision

入口以 Generic Host 建立、啟動、停止並釋放服務容器，App 註冊的背景服務隨 App 啟動與關閉一併啟停。這樣需要背景服務的 App 不必在入口之外另接一套生命週期，不註冊背景服務的 App 行為與直接建立容器相同。

- 沿用 `ServiceCollection` 直接建立容器：相依最少，但需要背景服務的 App 必須自行在入口之外啟動與停止它們。

## Consequences

日後若為了減少相依，把入口改回直接建立 `ServiceCollection` 容器，或在入口內另建第二個容器，背景服務將不再隨 App 啟停，依賴它的 App 會在升級後靜默失去背景工作。入口建立 Host 的方式見 `src/DesktopKit.Hosting` 與[入門指南的「啟動流程組裝」](../articles/getting-started.md#啟動流程組裝)。
