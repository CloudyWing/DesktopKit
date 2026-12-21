namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 還原視窗所需的最小操作，讓流程可在不建立 <c>Window</c> 的情況下驗證。
/// </summary>
internal interface IWindowSurface {
    bool IsVisible { get; }

    bool IsMinimized { get; }

    bool Topmost { get; set; }

    void Show();

    void Normalize();

    bool TryForeground();

    bool Activate();

    void Flash();
}
