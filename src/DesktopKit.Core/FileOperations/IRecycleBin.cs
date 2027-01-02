namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 資源回收筒的抽象，讓刪除可以還原。
/// </summary>
/// <remarks>
/// <see cref="RecycleAsync" /> 與 <see cref="RestoreAsync" /> 可能在任何執行緒呼叫，需要特定執行緒時由實作自行切換。
/// </remarks>
public interface IRecycleBin {
    /// <summary>
    /// 取得目前環境是否支援資源回收筒。
    /// </summary>
    bool IsSupported { get; }

    /// <summary>
    /// 把檔案或資料夾送到資源回收筒。
    /// </summary>
    /// <param name="path">完整路徑。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>送出結果；成功時含還原權杖。</returns>
    Task<RecycleResult> RecycleAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// 把資源回收筒中的項目還原到原路徑，不覆寫任何既有路徑。
    /// </summary>
    /// <param name="token"><see cref="RecycleAsync" /> 回傳的權杖。</param>
    /// <param name="originalPath">原路徑。</param>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>還原結果；項目已重新送回資源回收筒時含新的權杖。</returns>
    Task<RecycleRestoreOutcome> RestoreAsync(string token, string originalPath, CancellationToken cancellationToken = default);
}
