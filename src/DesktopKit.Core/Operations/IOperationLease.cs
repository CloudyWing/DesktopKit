namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 表示進行中作業的使用權。釋放租約時作業結束。
/// </summary>
public interface IOperationLease : IAsyncDisposable {
    /// <summary>
    /// 取得作業的取消權杖。呼叫端傳入的權杖被取消，或協調器以要求取消進行中作業的方式停止接受作業時，此權杖會被取消。
    /// 租約釋放後為已取消的權杖。
    /// </summary>
    CancellationToken CancellationToken { get; }
}
