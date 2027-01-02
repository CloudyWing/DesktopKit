namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 執行可復原的檔案操作，並保存操作紀錄供日後還原。
/// </summary>
/// <remarks>
/// 服務假設同一個紀錄檔只被一個程序使用；同一程序內的執行、還原與清除紀錄會序列化，讀取紀錄不等待進行中的操作。
/// 正向操作一律不覆寫既有路徑，還原遇到衝突時略過該項，不覆寫任何檔案。
/// </remarks>
public interface IFileOperationService {
    /// <summary>
    /// 在操作紀錄改變時發生，可能在任何執行緒觸發。
    /// </summary>
    event EventHandler? HistoryChanged;

    /// <summary>
    /// 取得操作紀錄，由新到舊排列。
    /// </summary>
    /// <returns>群組清單。</returns>
    IReadOnlyList<FileOperationGroup> GetHistory();

    /// <summary>
    /// 依序執行一組操作；某一項失敗時記為失敗並繼續後續項目。
    /// </summary>
    /// <param name="request">要執行的操作。</param>
    /// <param name="cancellationToken">取消權杖；取消時尚未執行的項目記為未開始，已執行的項目保留在紀錄。</param>
    /// <returns>執行後的群組，含各項結果。</returns>
    /// <remarks>
    /// 執行過程擲出未預期的例外（例如 <see cref="IRecycleBin" /> 的實作擲出非呼叫端取消的 <see cref="OperationCanceledException" />）時，
    /// 已處理過的項目仍會記入紀錄後再重新擲出該例外，擲出例外的那一項不會記錄。紀錄保存失敗時不遮蓋原本的例外。
    /// 沒有任何項目被處理過時不建立群組。
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="request" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException">顯示名稱為空白，或沒有任何操作。</exception>
    /// <exception cref="IOException">檔案操作已執行，但紀錄檔寫入失敗。</exception>
    /// <exception cref="OperationCanceledException">呼叫端取消。</exception>
    Task<FileOperationGroup> ExecuteAsync(FileOperationRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// 依相反順序還原整個群組。
    /// </summary>
    /// <param name="groupId">群組識別碼。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>還原結果；找不到群組時為略過原因 <see cref="FileUndoSkipReason.NotFound" />。</returns>
    /// <remarks>
    /// 還原過程擲出未預期的例外時，已完成還原的項目仍會發佈、保存並觸發 <see cref="HistoryChanged" /> 後再重新擲出該例外；
    /// 紀錄保存失敗時不遮蓋原本的例外。
    /// </remarks>
    /// <exception cref="IOException">還原已執行，但紀錄檔寫入失敗。</exception>
    Task<FileUndoResult> UndoGroupAsync(Guid groupId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 還原群組中的單一項目。
    /// </summary>
    /// <param name="groupId">群組識別碼。</param>
    /// <param name="entryId">項目識別碼。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>還原結果；找不到群組或項目時為略過原因 <see cref="FileUndoSkipReason.NotFound" />。</returns>
    /// <exception cref="IOException">還原已執行，但紀錄檔寫入失敗。</exception>
    Task<FileUndoResult> UndoEntryAsync(Guid groupId, Guid entryId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 清空操作紀錄；不異動任何檔案，也不清空資源回收筒。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>表示作業的工作。</returns>
    Task ClearHistoryAsync(CancellationToken cancellationToken = default);
}
