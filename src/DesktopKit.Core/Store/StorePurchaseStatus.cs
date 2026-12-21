namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 購買要求的結果類別。
/// </summary>
public enum StorePurchaseStatus {
    /// <summary>
    /// 購買成功。
    /// </summary>
    Succeeded,

    /// <summary>
    /// 使用者已擁有該商品。
    /// </summary>
    AlreadyPurchased,

    /// <summary>
    /// 使用者取消，或購買未完成。
    /// </summary>
    NotPurchased,

    /// <summary>
    /// 網路錯誤。
    /// </summary>
    NetworkError,

    /// <summary>
    /// Store 伺服器錯誤。
    /// </summary>
    ServerError,

    /// <summary>
    /// 目前程序沒有套件身分，無法購買。
    /// </summary>
    Unavailable,

    /// <summary>
    /// 呼叫 Store 失敗，或收到無法辨識的狀態。
    /// </summary>
    Failed
}
