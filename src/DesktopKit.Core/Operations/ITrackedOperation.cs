namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 表示進行中的具名作業。釋放租約時作業結束並移出追蹤清單。
/// </summary>
public interface ITrackedOperation : IOperationLease {
    /// <summary>
    /// 取得作業的識別碼，供 <see cref="IOperationTracker.TryCancel(Guid)" /> 指定作業。
    /// </summary>
    Guid Id { get; }

    /// <summary>
    /// 取得顯示給使用者的作業名稱。
    /// </summary>
    string DisplayName { get; }

    /// <summary>
    /// 回報作業進度。租約釋放後呼叫無作用。
    /// </summary>
    /// <param name="percent">完成百分比，超出 0 至 100 的值會被限制在範圍內；進度不確定時為 <see langword="null" />。</param>
    /// <param name="detail">顯示在進度旁的說明；沒有時為 <see langword="null" />。</param>
    void ReportProgress(int? percent, string? detail = null);
}
