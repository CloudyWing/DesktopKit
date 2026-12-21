namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 追蹤視窗最近一次一般狀態的外框、最大化旗標與 DPI 的純邏輯，只在 UI 執行緒使用。
/// </summary>
internal sealed class WindowPlacementState {
    private PixelRect? normalBounds;
    private int dpi;
    private bool isMaximized;
    private bool pendingMaximize;
    private WindowPlacementSettings saved = new();

    /// <summary>
    /// 取得目前的快照與上次儲存的快照是否不同。
    /// </summary>
    internal bool IsDirty => !AreEqual(Snapshot(), saved);

    /// <summary>
    /// 以載入的位置初始化；沒有記憶時傳入 <see langword="null" />。載入的外框在觀察到實際的一般狀態外框之前沿用。
    /// </summary>
    internal void Initialize(WindowPlacementSettings? loaded) {
        if (loaded is { Left: { } left, Top: { } top, Width: { } width, Height: { } height }) {
            normalBounds = new PixelRect(left, top, width, height);
        }

        dpi = loaded?.Dpi ?? 0;
        isMaximized = loaded?.IsMaximized ?? false;
        saved = Snapshot();
    }

    /// <summary>
    /// 最小化啟動且記憶為最大化時，視窗第一次回到非最小化狀態才設為最大化。
    /// </summary>
    internal void SetPendingMaximize() {
        pendingMaximize = true;
    }

    /// <summary>
    /// 回報觀察到的外框。<paramref name="isNormalState" /> 由呼叫端依 HWND 的實際狀態計算，
    /// 為 <see langword="false" /> 時（最大化或最小化的轉換期間）不覆蓋一般狀態外框。
    /// </summary>
    internal void OnNormalBounds(PixelRect bounds, int boundsDpi, bool isNormalState) {
        if (!isNormalState) {
            return;
        }

        normalBounds = bounds;
        dpi = boundsDpi;
    }

    /// <summary>
    /// 回報視窗狀態改變。最小化不改變最大化旗標，因此最小化狀態不會被儲存。
    /// </summary>
    /// <returns>視窗應立即設為最大化時為 <see langword="true" />（最小化啟動後第一次還原）。</returns>
    internal bool OnStateChanged(PlacementWindowState state) {
        switch (state) {
            case PlacementWindowState.Maximized:
                isMaximized = true;
                pendingMaximize = false;
                return false;
            case PlacementWindowState.Normal:
                isMaximized = false;
                if (pendingMaximize) {
                    pendingMaximize = false;
                    isMaximized = true;
                    return true;
                }

                return false;
            default:
                return false;
        }
    }

    internal WindowPlacementSettings Snapshot() {
        return new WindowPlacementSettings {
            Left = normalBounds?.X,
            Top = normalBounds?.Y,
            Width = normalBounds?.Width,
            Height = normalBounds?.Height,
            Dpi = dpi,
            IsMaximized = isMaximized
        };
    }

    internal void MarkSaved(WindowPlacementSettings snapshot) {
        saved = snapshot;
    }

    private static bool AreEqual(WindowPlacementSettings left, WindowPlacementSettings right) {
        return left.Left == right.Left
            && left.Top == right.Top
            && left.Width == right.Width
            && left.Height == right.Height
            && left.Dpi == right.Dpi
            && left.IsMaximized == right.IsMaximized;
    }
}
