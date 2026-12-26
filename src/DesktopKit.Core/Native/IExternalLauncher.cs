namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 以系統預設程式開啟網址與資料夾的服務介面。實作由 <c>CloudyWing.DesktopKit.Wpf</c> 或 App 提供。
/// 檔案的開啟與選取見 <see cref="IFileLauncher" />。
/// </summary>
/// <remarks>
/// 網址與路徑常來自不受信任的來源（網頁內容、設定檔），被拒絕是預期結果，因此以 <see cref="ExternalLaunchStatus" /> 回報，
/// 不擲例外。參數為 <see langword="null" /> 屬程式錯誤，擲出 <see cref="ArgumentNullException" />。
/// </remarks>
public interface IExternalLauncher {
    /// <summary>
    /// 以預設瀏覽器開啟網址。
    /// </summary>
    /// <param name="url">要開啟的網址。</param>
    /// <param name="cancellationToken">啟動前檢查的取消權杖。</param>
    /// <returns>開啟結果。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="url" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">權杖在啟動前已取消。</exception>
    Task<ExternalLaunchStatus> OpenUrlAsync(string url, CancellationToken cancellationToken = default);

    /// <summary>
    /// 以檔案總管開啟資料夾。
    /// </summary>
    /// <param name="path">資料夾的完整路徑。</param>
    /// <param name="cancellationToken">啟動前檢查的取消權杖。</param>
    /// <returns>開啟結果；資料夾不存在時為 <see cref="ExternalLaunchStatus.NotFound" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">權杖在啟動前已取消。</exception>
    Task<ExternalLaunchStatus> OpenFolderAsync(string path, CancellationToken cancellationToken = default);
}
