namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新流程所處的階段。
/// </summary>
public enum UpdatePhase {
    /// <summary>
    /// 目前不是安裝版，無法自動更新。
    /// </summary>
    NotInstalled,

    /// <summary>
    /// 尚未檢查更新。
    /// </summary>
    Idle,

    /// <summary>
    /// 正在檢查更新。
    /// </summary>
    Checking,

    /// <summary>
    /// 目前已是最新版本。
    /// </summary>
    UpToDate,

    /// <summary>
    /// 有可用的新版本。
    /// </summary>
    Available,

    /// <summary>
    /// 正在下載新版本。
    /// </summary>
    Downloading,

    /// <summary>
    /// 新版本已下載完成，等待套用。
    /// </summary>
    Ready,

    /// <summary>
    /// 正在套用更新。
    /// </summary>
    Applying,

    /// <summary>
    /// 檢查或下載失敗。
    /// </summary>
    Failed,

    /// <summary>
    /// 目前以 MSIX 套件身分執行，由 Microsoft Store 更新，不檢查也不下載 Velopack 更新。
    /// </summary>
    ManagedByStore
}
