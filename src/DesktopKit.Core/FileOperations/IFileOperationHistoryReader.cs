namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 以非同步方式讀取檔案操作紀錄。
/// </summary>
public interface IFileOperationHistoryReader {
    /// <summary>
    /// 取得操作紀錄，排序與內容和 <see cref="IFileOperationService.GetHistory" /> 相同。第一次讀取紀錄檔時不占用呼叫端執行緒。
    /// </summary>
    /// <remarks>
    /// 紀錄已載入時直接回傳目前的內容。讀取不等待正在執行的操作，項目全部處理完之前回傳的內容不含該群組。
    /// 群組可能在紀錄檔寫入完成前就讀得到，是否保存成功以 <see cref="IFileOperationService.ExecuteAsync" /> 的結果為準。
    /// 取消只結束本次呼叫的等待，其他呼叫端不受影響。讀取紀錄檔失敗時不保存失敗結果，下一次呼叫重新讀取。
    /// </remarks>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>依建立時間由新到舊排列的操作群組。</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> 已取消。</exception>
    /// <exception cref="IOException">讀取紀錄檔失敗。</exception>
    /// <exception cref="UnauthorizedAccessException">沒有讀取紀錄檔的權限。</exception>
    Task<IReadOnlyList<FileOperationGroup>> GetHistoryAsync(CancellationToken cancellationToken = default);
}
