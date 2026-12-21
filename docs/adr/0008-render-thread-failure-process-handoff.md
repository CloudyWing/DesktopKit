---
status: accepted
date: 2026-12-17
---

# ADR-0008：繪圖執行緒失效以換新程序處理，不改用軟體繪圖

## Context

顯示或電源狀態變更後，WPF 繪圖執行緒可能失效（`COMException` 0x88980406），合成分區失效後同一程序內無法恢復繪圖，App 會停止回應或顯示錯誤後結束。當時的來源為 desktop-kit-render-failure-recovery 線的需求摘要排除項目、設計文件的技術選型章節與事前的失效評估報告，經使用者同意後建立。

## Decision

偵測到失效（例外或 UI 執行緒停止回應）時，以相同的執行檔與參數啟動新程序，再結束失效的程序。失效範圍是整個程序，只有換新程序能讓繪圖恢復。

- 改用軟體繪圖（`RenderOptions.ProcessRenderMode = SoftwareOnly`）：採用 DesktopKit 的 App 實測後，WebView2 區域整片空白。
- 在同一程序內重建 WebView：既有的 WebView 重建只換掉 WebView，繪圖執行緒仍處於失效狀態，畫面無法恢復。

## Consequences

換新程序會略過關閉流程，未儲存的狀態會遺失，因此換手前先等待進行中的作業，並以次數上限避免反覆重啟。為了避免重啟而把換手改成軟體繪圖或程序內重試，會讓 App 在失效後回到停止回應或錯誤後結束的狀態。
