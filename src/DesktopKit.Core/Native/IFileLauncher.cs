namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 以系統預設程式開啟檔案、在檔案總管中選取項目的服務介面。實作由 <c>CloudyWing.DesktopKit.Wpf</c> 或 App 提供。
/// </summary>
/// <remarks>
/// 路徑常來自不受信任的來源（拖放、設定檔），被拒絕是預期結果，因此以 <see cref="ExternalLaunchStatus" /> 回報，
/// 不擲例外。參數為 <see langword="null" /> 屬程式錯誤，擲出 <see cref="ArgumentNullException" />。
/// </remarks>
public interface IFileLauncher {
    /// <summary>
    /// 以系統預設程式開啟檔案。
    /// </summary>
    /// <param name="path">檔案的完整路徑。</param>
    /// <param name="cancellationToken">啟動前檢查的取消權杖。</param>
    /// <returns>
    /// 開啟結果。副檔名不被允許時為 <see cref="ExternalLaunchStatus.Rejected" />，檔案不存在時為
    /// <see cref="ExternalLaunchStatus.NotFound" />；<see cref="ExternalLaunchStatus.Started" /> 只表示已交給系統。
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">權杖在啟動前已取消。</exception>
    Task<ExternalLaunchStatus> OpenFileAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// 在檔案總管開啟所在資料夾並選取指定的檔案或資料夾。
    /// </summary>
    /// <param name="path">檔案或資料夾的完整路徑。</param>
    /// <param name="cancellationToken">啟動前檢查的取消權杖。</param>
    /// <returns>開啟結果；項目不存在時為 <see cref="ExternalLaunchStatus.NotFound" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">權杖在啟動前已取消。</exception>
    Task<ExternalLaunchStatus> ShowInFolderAsync(string path, CancellationToken cancellationToken = default);
}
