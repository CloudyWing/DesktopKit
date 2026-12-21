namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 更新引擎，是 Velopack 的唯一接縫，也是測試替身與模擬的注入點。
/// </summary>
public interface IUpdateEngine {
    /// <summary>
    /// 取得目前是否為安裝版。
    /// </summary>
    bool IsInstalled { get; }

    /// <summary>
    /// 取得目前版本。
    /// </summary>
    string CurrentVersion { get; }

    /// <summary>
    /// 取得是否已有下載完成、等待套用的更新。
    /// </summary>
    bool HasPendingUpdate { get; }

    /// <summary>
    /// 檢查指定來源是否有新版本。
    /// </summary>
    /// <param name="source">更新來源。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>新版本，沒有新版本時為 <see langword="null" />。</returns>
    Task<UpdateOffer?> CheckAsync(UpdateSourceSelection source, CancellationToken cancellationToken);

    /// <summary>
    /// 下載新版本。已下載時略過傳輸並回報 100。
    /// </summary>
    /// <param name="offer">要下載的新版本。</param>
    /// <param name="progress">進度回報，值為 0 至 100。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>代表下載作業的工作。</returns>
    Task DownloadAsync(UpdateOffer offer, IProgress<int> progress, CancellationToken cancellationToken);

    /// <summary>
    /// 套用更新並重新啟動。未安裝時擲出 <see cref="InvalidOperationException" />。
    /// </summary>
    /// <param name="offer">要套用的新版本。</param>
    void ApplyAndRestart(UpdateOffer offer);

    /// <summary>
    /// 在目前處理序結束後套用更新，未安裝時不做事。
    /// </summary>
    /// <param name="offer">要套用的新版本，<see langword="null" /> 表示套用最新已下載的版本。</param>
    void ApplyOnExit(UpdateOffer? offer);
}
