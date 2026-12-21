---
status: accepted
date: 2026-12-16
---

# ADR-0007：執行期切換語言以程序層級文化加重建路由子樹實作

## Context

介面語言原本在啟動時決定，改為執行中切換後，DesktopKit 元件、MudBlazor 外框與 App 自己的頁面都要立即改用新語言，而 App 頁面常在初始化時快取文字。當時的來源為 desktop-kit-store-undo-culture 線的需求摘要（執行中切換語言，不需重新啟動）與設計文件的技術選型表，經使用者同意後建立。

## Decision

DesktopKit 保存一個程序層級的介面文化，文字解析先讀它，沒有設定時才讀執行緒的 `CurrentUICulture`；切換時 `AppShell` 以文化為 key 重建路由子樹，讓所有頁面重新初始化。這樣不需要每個元件各自訂閱，也涵蓋 App 自己快取文字的頁面。

- 只設定 `CultureInfo.CurrentUICulture`：非同步接續會還原為舊的文化，畫面可能讀到舊語言。
- 每個元件各自訂閱語言變更：涵蓋不到 App 在初始化時快取文字的頁面。
- 重建整個 WebView：會重新載入頁面與 JS 狀態，切換時間較長。

## Consequences

切換語言時頁面會重新初始化，捲動位置與未儲存的輸入會重設。把文字解析改回只讀 `CurrentUICulture`，或為了效能拿掉路由子樹的 key 改成逐元件訂閱，都會讓切換後畫面殘留舊語言。
