namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 全部螢幕的邊界與 DPI 快照，不含裝置名稱與工作區。比較時不受列舉順序影響。
/// </summary>
internal sealed class DisplayConfiguration : IEquatable<DisplayConfiguration> {
    private readonly DisplayMonitor[] monitors;

    internal DisplayConfiguration(IEnumerable<DisplayMonitor> monitors) {
        ArgumentNullException.ThrowIfNull(monitors);

        this.monitors = [.. monitors.OrderBy(monitor => monitor.Left)
            .ThenBy(monitor => monitor.Top)
            .ThenBy(monitor => monitor.Right)
            .ThenBy(monitor => monitor.Bottom)
            .ThenBy(monitor => monitor.DpiX)
            .ThenBy(monitor => monitor.DpiY)];
    }

    /// <summary>
    /// 取得螢幕數量。
    /// </summary>
    internal int MonitorCount => monitors.Length;

    /// <summary>
    /// 讀取目前的螢幕配置。
    /// </summary>
    /// <returns>任一螢幕的邊界或 DPI 讀取失敗時為 <see langword="null" />。</returns>
    internal static DisplayConfiguration? TryRead() {
        List<DisplayMonitor> monitors = [];
        bool isComplete = true;
        bool isEnumerated = NativeMethods.EnumDisplayMonitors(
            0,
            0,
            (handle, _, _, _) => {
                NativeMethods.NativeMonitorInfo info = new() {
                    Size = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.NativeMonitorInfo>()
                };
                if (!NativeMethods.GetMonitorInfo(handle, ref info)
                    || NativeMethods.GetDpiForMonitor(handle, NativeMethods.MdtEffectiveDpi, out uint dpiX, out uint dpiY) < 0
                ) {
                    isComplete = false;
                    return false;
                }

                NativeMethods.NativeRect bounds = info.Monitor;
                monitors.Add(new DisplayMonitor(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, dpiX, dpiY));
                return true;
            },
            0
        );

        return isEnumerated && isComplete ? new DisplayConfiguration(monitors) : null;
    }

    /// <inheritdoc />
    public bool Equals(DisplayConfiguration? other) {
        return other is not null && monitors.AsSpan().SequenceEqual(other.monitors);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) {
        return Equals(obj as DisplayConfiguration);
    }

    /// <inheritdoc />
    public override int GetHashCode() {
        HashCode hash = new();
        foreach (DisplayMonitor monitor in monitors) {
            hash.Add(monitor);
        }

        return hash.ToHashCode();
    }
}
