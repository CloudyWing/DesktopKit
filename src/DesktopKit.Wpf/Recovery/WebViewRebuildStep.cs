namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 重建流程中記錄的步驟。
/// </summary>
internal enum WebViewRebuildStep {
    CaptureRoute,
    CreateView,
    RemoveHalfBuilt,
    CollapseOldView,
    DetachPrompts,
    StartRouteRestore,
    DisposeOldView,
    WaitForRelease,
    ForceDisposeOldView,
    RemoveOldView,
    WaitRouteRestore,
    ReadEnvironment
}
