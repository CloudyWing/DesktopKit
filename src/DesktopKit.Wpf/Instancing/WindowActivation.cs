using System.Windows;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 還原並置前既有視窗的輔助方法。
/// </summary>
public static class WindowActivation {
    /// <summary>
    /// 還原視窗（含隱藏與最小化的情況）並置前。必須在視窗所屬的 UI 執行緒呼叫。
    /// </summary>
    /// <param name="window">要還原的視窗。</param>
    /// <exception cref="ArgumentNullException"><paramref name="window" /> 為 <see langword="null" />。</exception>
    public static void Restore(Window window) {
        ArgumentNullException.ThrowIfNull(window);

        WindowRestoreFlow.Restore(new WindowSurface(window));
    }
}
