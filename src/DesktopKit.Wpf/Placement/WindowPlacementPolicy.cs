namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 依儲存的位置與目前的螢幕配置，判定要還原的位置與尺寸。座標全程是實體像素，不經過 WPF 的裝置獨立單位換算。
/// </summary>
internal static class WindowPlacementPolicy {
    internal const int TitleBarProbeHeight = 40;
    internal const int MinVisibleWidth = 100;
    internal const int MinVisibleHeight = 20;

    private const int MaxSize = 32767;
    private const int MaxCoordinate = 100000;

    /// <param name="settings">儲存的位置。</param>
    /// <param name="monitorFromRect">查詢與矩形相交的螢幕；不與任何螢幕相交時回傳 <see langword="null" />。</param>
    /// <param name="fixedSize">視窗不可調整大小時的目前尺寸；非 <see langword="null" /> 時尺寸一律使用它，只還原位置。</param>
    internal static PlacementDecision Resolve(
        WindowPlacementSettings settings,
        Func<PixelRect, MonitorInfo?> monitorFromRect,
        (int Width, int Height)? fixedSize
    ) {
        // 位置失效但記憶為最大化時，仍以最大化顯示在預設螢幕。
        PlacementDecision defaultPosition = new(false, default, settings.IsMaximized);

        if (settings.Left is not { } left
            || settings.Top is not { } top
            || settings.Width is not { } width
            || settings.Height is not { } height
        ) {
            return defaultPosition;
        }

        if (width is < 1 or > MaxSize
            || height is < 1 or > MaxSize
            || Math.Abs((long)left) > MaxCoordinate
            || Math.Abs((long)top) > MaxCoordinate
        ) {
            return defaultPosition;
        }

        // 標題列探測區：以儲存的外框頂端一段高度判定螢幕，使用者至少要能抓到標題列。
        MonitorInfo? monitor = monitorFromRect(new PixelRect(left, top, width, Math.Min(height, TitleBarProbeHeight)));
        if (monitor is not { } info) {
            return defaultPosition;
        }

        int scaledWidth = width;
        int scaledHeight = height;
        if (fixedSize is { } fixedValue) {
            scaledWidth = fixedValue.Width;
            scaledHeight = fixedValue.Height;
        } else if (settings.Dpi > 0 && info.Dpi > 0 && settings.Dpi != info.Dpi) {
            scaledWidth = Scale(width, info.Dpi, settings.Dpi);
            scaledHeight = Scale(height, info.Dpi, settings.Dpi);
        }

        PixelRect probe = new(left, top, scaledWidth, Math.Min(scaledHeight, TitleBarProbeHeight));
        (long visibleWidth, long visibleHeight) = probe.IntersectionWith(info.WorkArea);
        if (visibleWidth < Math.Min(MinVisibleWidth, probe.Width) || visibleHeight < Math.Min(MinVisibleHeight, probe.Height)) {
            return defaultPosition;
        }

        return new PlacementDecision(true, new PixelRect(left, top, scaledWidth, scaledHeight), settings.IsMaximized);
    }

    // 以 long 運算並四捨五入，防止溢位。
    private static int Scale(int value, int monitorDpi, int savedDpi) {
        long scaled = (((long)value * monitorDpi) + (savedDpi / 2)) / savedDpi;
        return (int)Math.Clamp(scaled, 1, int.MaxValue);
    }
}
