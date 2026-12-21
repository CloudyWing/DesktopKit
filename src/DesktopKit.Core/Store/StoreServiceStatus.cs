namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// Store 授權查詢的服務狀態。
/// </summary>
public enum StoreServiceStatus {
    /// <summary>
    /// 已取得授權資料。
    /// </summary>
    Available,

    /// <summary>
    /// 目前程序沒有套件身分，無法使用 Store 授權。
    /// </summary>
    Unavailable,

    /// <summary>
    /// 呼叫 Store 失敗，例如無法取得主視窗、網路錯誤或系統例外。
    /// </summary>
    Failed
}
