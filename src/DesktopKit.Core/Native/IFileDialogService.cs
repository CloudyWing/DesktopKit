namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 顯示系統檔案對話框的服務介面。本套件只定義介面，實作與註冊由 App 或其他套件提供。
/// </summary>
/// <remarks>
/// <para>
/// 每個方法的回傳值都是所選項目的完整路徑。使用者取消對話框時回傳 <see langword="null" />，取消不是錯誤，不擲例外。
/// </para>
/// <para>
/// 所有方法可由任何執行緒呼叫，實作負責切到 UI 執行緒。<c>cancellationToken</c> 在對話框顯示前已取消時擲出
/// <see cref="OperationCanceledException" />，對話框顯示之後取消權杖不會中斷對話框。
/// </para>
/// <para>
/// <c>InitialDirectory</c> 不存在時由實作忽略，由系統決定初始位置；<c>Title</c> 與 <c>SuggestedFileName</c> 為
/// <see langword="null" /> 時使用系統預設。需要多選時使用 <see cref="IMultiFileDialogService" />；另存新檔是否詢問取代由 <see cref="SaveFilePickerOptions.IsOverwritePromptEnabled" /> 決定。選項物件為 <see langword="null" /> 時，實作擲出 <see cref="ArgumentNullException" />。
/// </para>
/// </remarks>
public interface IFileDialogService {
    /// <summary>
    /// 顯示開啟檔案對話框。
    /// </summary>
    /// <param name="options">對話框選項。</param>
    /// <param name="cancellationToken">對話框顯示前檢查的取消權杖。</param>
    /// <returns>所選檔案的完整路徑；使用者取消時為 <see langword="null" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">權杖在對話框顯示前已取消。</exception>
    Task<string?> PickFileAsync(FilePickerOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// 顯示選取資料夾對話框。
    /// </summary>
    /// <param name="options">對話框選項。</param>
    /// <param name="cancellationToken">對話框顯示前檢查的取消權杖。</param>
    /// <returns>所選資料夾的完整路徑；使用者取消時為 <see langword="null" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">權杖在對話框顯示前已取消。</exception>
    Task<string?> PickFolderAsync(FolderPickerOptions options, CancellationToken cancellationToken = default);

    /// <summary>
    /// 顯示另存新檔對話框。
    /// </summary>
    /// <param name="options">對話框選項。</param>
    /// <param name="cancellationToken">對話框顯示前檢查的取消權杖。</param>
    /// <returns>使用者指定的儲存路徑；使用者取消時為 <see langword="null" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">權杖在對話框顯示前已取消。</exception>
    Task<string?> PickSaveFileAsync(SaveFilePickerOptions options, CancellationToken cancellationToken = default);
}
