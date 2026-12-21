namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以實體像素表示的矩形（螢幕座標）。
/// </summary>
internal readonly record struct PixelRect(int X, int Y, int Width, int Height) {
    internal long Right => (long)X + Width;

    internal long Bottom => (long)Y + Height;

    /// <summary>
    /// 取得與另一個矩形相交的寬高；不相交時為 0。
    /// </summary>
    internal (long Width, long Height) IntersectionWith(PixelRect other) {
        long left = Math.Max(X, other.X);
        long top = Math.Max(Y, other.Y);
        long right = Math.Min(Right, other.Right);
        long bottom = Math.Min(Bottom, other.Bottom);
        return (Math.Max(0, right - left), Math.Max(0, bottom - top));
    }
}

/// <summary>
/// 螢幕的工作區（實體像素的螢幕座標）與 DPI，<paramref name="Dpi" /> 為 0 表示未知。
/// </summary>
internal readonly record struct MonitorInfo(PixelRect WorkArea, int Dpi);

/// <summary>
/// 還原位置的判定結果。<paramref name="ApplyBounds" /> 為 <see langword="false" /> 即「回到預設位置」，追蹤器不移動視窗。
/// </summary>
internal readonly record struct PlacementDecision(bool ApplyBounds, PixelRect Bounds, bool Maximize);

/// <summary>
/// 視窗狀態，與 <see cref="System.Windows.WindowState" /> 一一對應，使純邏輯不依賴 WPF 型別。
/// </summary>
internal enum PlacementWindowState {
    Normal,
    Minimized,
    Maximized
}
