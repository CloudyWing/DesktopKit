namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 一次要執行的一組檔案操作。
/// </summary>
public sealed class FileOperationRequest {
    /// <summary>
    /// 取得顯示在操作紀錄的名稱。
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// 取得依序執行的操作；至少要有一項。
    /// </summary>
    public required IReadOnlyList<FileOperation> Operations { get; init; }

    /// <summary>
    /// 取得接收執行進度的物件；<see langword="null" /> 表示不回報。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 取得執行權並載入紀錄後回報一次已處理 0 項，之後每一項得到結果回報一次。呼叫時已取消、等待執行權時取消或載入紀錄失敗時不回報；
    /// 某一項因取消或未預期的例外而沒有結果時不回報該項。紀錄寫入與方法返回不另外回報，已處理數等於總數只代表項目處理完畢，
    /// 完成以方法返回為準。
    /// </para>
    /// <para>
    /// <see cref="IProgress{T}.Report" /> 在執行操作的背景執行緒同步呼叫，此時服務持有執行權，因此不可在其中同步等待同一服務的執行、還原或清除紀錄。
    /// <c>Report</c> 擲出的例外不影響執行，也不視為取消，每次執行只記錄第一次。在 <c>Report</c> 內取消權杖時，於下一項開始前生效。
    /// </para>
    /// <para>
    /// <see cref="Progress{T}" /> 把處理常式投遞到建構時的同步內容，處理常式的例外不會回到服務，服務攔不到；投遞也可能在方法返回後才執行。
    /// </para>
    /// <para>
    /// App 自訂的 <see cref="IFileOperationService" /> 可能不支援本屬性。
    /// </para>
    /// </remarks>
    public IProgress<FileOperationProgress>? Progress { get; init; }
}
