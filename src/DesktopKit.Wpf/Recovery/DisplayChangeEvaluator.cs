namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 比對目前與建立 WebView 時的螢幕配置，並確認畫面是否仍可呈現。
/// </summary>
internal sealed class DisplayChangeEvaluator {
    private readonly Func<DisplayConfiguration?> readConfiguration;
    private readonly Func<bool> isControlVisible;
    private readonly Func<bool?> readFrontBufferAvailable;
    private DisplayConfiguration? baseline;

    internal DisplayChangeEvaluator(
        Func<DisplayConfiguration?> readConfiguration,
        Func<bool> isControlVisible,
        Func<bool?> readFrontBufferAvailable
    ) {
        ArgumentNullException.ThrowIfNull(readConfiguration);
        ArgumentNullException.ThrowIfNull(isControlVisible);
        ArgumentNullException.ThrowIfNull(readFrontBufferAvailable);

        this.readConfiguration = readConfiguration;
        this.isControlVisible = isControlVisible;
        this.readFrontBufferAvailable = readFrontBufferAvailable;
    }

    /// <summary>
    /// 以目前的螢幕配置作為基準。
    /// </summary>
    internal void CaptureBaseline() {
        try {
            baseline = readConfiguration();
        } catch (Exception) {
            // 呼叫端在建立 WebView 的流程內，不可擲出。沒有基準時之後的判斷會要求重建並記錄。
            baseline = null;
        }
    }

    /// <summary>
    /// 判斷目前是否需要重建。讀取委派的例外原樣傳出。
    /// </summary>
    internal DisplayChangeVerdict Evaluate() {
        DisplayConfiguration? current = readConfiguration();
        if (baseline is null || current is null) {
            return DisplayChangeVerdict.ConfigurationUnknown;
        }

        if (!current.Equals(baseline)) {
            return DisplayChangeVerdict.ConfigurationChanged;
        }

        return isControlVisible() && readFrontBufferAvailable() == true
            ? DisplayChangeVerdict.Presentable
            : DisplayChangeVerdict.NotPresentable;
    }
}
