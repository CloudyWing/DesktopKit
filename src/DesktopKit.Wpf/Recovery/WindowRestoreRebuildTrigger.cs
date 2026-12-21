namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 判定視窗是否由隱藏狀態還原：曾經可見、變為不可見、再變為可見時才需要重建。
/// </summary>
internal sealed class WindowRestoreRebuildTrigger {
    private bool hasBeenVisible;
    private bool isVisible;

    internal WindowRestoreRebuildTrigger(bool initiallyVisible) {
        hasBeenVisible = initiallyVisible;
        isVisible = initiallyVisible;
    }

    /// <summary>
    /// 回報視窗可見性改變。
    /// </summary>
    /// <param name="newIsVisible">改變後是否可見。</param>
    /// <returns>視窗由隱藏狀態還原，應該排程重建時為 <see langword="true" />。</returns>
    internal bool OnVisibilityChanged(bool newIsVisible) {
        bool isRestored = newIsVisible && hasBeenVisible && !isVisible;
        isVisible = newIsVisible;
        hasBeenVisible |= newIsVisible;
        return isRestored;
    }

    /// <summary>
    /// 回報視窗可見性改變，並在視窗由隱藏狀態還原時依 <see cref="RecoveryTriggerMap.SkipsDebounce" /> 的結果觸發排程。
    /// </summary>
    /// <param name="newIsVisible">改變後是否可見。</param>
    /// <param name="trigger">排程觸發委派，參數為觸發原因與是否略過防抖。</param>
    internal void OnVisibilityChanged(bool newIsVisible, Action<string, bool> trigger) {
        if (OnVisibilityChanged(newIsVisible)) {
            trigger(
                RecoveryTriggers.WindowRestoredFromHidden.ToString(),
                RecoveryTriggerMap.SkipsDebounce(RecoveryTriggers.WindowRestoredFromHidden)
            );
        }
    }
}
