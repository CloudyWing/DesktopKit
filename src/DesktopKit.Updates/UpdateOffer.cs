namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新來源提供的新版本。
/// </summary>
public sealed record UpdateOffer {
    /// <summary>
    /// 取得新版本的版號。
    /// </summary>
    public required string Version { get; init; }

    /// <summary>
    /// 取得新版本的版本說明（Markdown 純文字），來源沒有提供時為 <see langword="null" />。
    /// </summary>
    public string? ReleaseNotes { get; init; }

    /// <summary>
    /// 取得新版本是否已下載完成、等待套用，例如上次執行時已下載、尚未重新啟動。只供更新引擎與服務使用，不屬於公開面。
    /// </summary>
    internal bool IsDownloaded { get; init; }

    /// <summary>
    /// 取得 Velopack 回傳的更新資訊，只供 <c>VelopackUpdateEngine</c> 使用，不屬於公開面。
    /// </summary>
    internal Velopack.UpdateInfo? Source { get; init; }

    /// <summary>
    /// 取得檢查到此版本的更新來源，下載與套用依此核對，不屬於公開面。
    /// </summary>
    internal UpdateSourceSelection? Selection { get; init; }
}
