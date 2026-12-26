namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 顯示可一次選取多個檔案的系統對話框服務介面。本套件只定義介面，實作與註冊由 App 或其他套件提供。
/// </summary>
/// <remarks>
/// <para>
/// 執行緒、權杖與選項的行為同 <see cref="IFileDialogService.PickFileAsync" />。
/// </para>
/// <para>
/// 與 <see cref="IFileDialogService" /> 分開定義，未註冊時在取得服務時就會失敗，不會以單選結果代替。
/// </para>
/// </remarks>
public interface IMultiFileDialogService {
    /// <summary>
    /// 顯示可多選的開啟檔案對話框。
    /// </summary>
    /// <param name="options">對話框選項。</param>
    /// <param name="cancellationToken">對話框顯示前檢查的取消權杖。</param>
    /// <returns>
    /// 所選檔案的完整路徑，順序為系統對話框提供的順序；使用者取消或應用程式已在關閉時為空清單。
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="OperationCanceledException">權杖在對話框顯示前已取消。</exception>
    Task<IReadOnlyList<string>> PickFilesAsync(FilePickerOptions options, CancellationToken cancellationToken = default);
}
