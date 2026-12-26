namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// Store 商品查詢的結果狀態。
/// </summary>
public enum StoreProductInfoStatus {
    /// <summary>
    /// 已取得商品資訊。
    /// </summary>
    Available,

    /// <summary>
    /// 目前程序沒有套件身分，無法查詢 Store。
    /// </summary>
    Unavailable,

    /// <summary>
    /// 查詢成功，但 Store 沒有回傳指定 Store ID 的商品。
    /// </summary>
    NotFound,

    /// <summary>
    /// 呼叫 Store 失敗，例如離線、逾時或系統例外。
    /// </summary>
    Failed
}
