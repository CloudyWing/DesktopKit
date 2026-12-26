namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 外部啟動的結果。
/// </summary>
public enum ExternalLaunchStatus {
    /// <summary>
    /// 已交給系統 shell 開啟。
    /// </summary>
    Started = 0,

    /// <summary>
    /// 目標不符合規則而被拒絕，例如網址不合法、協定不被允許、含帳號密碼、路徑不是完整路徑，或檔案的副檔名不被允許。
    /// </summary>
    Rejected = 1,

    /// <summary>
    /// 目標不存在；要開啟資料夾而路徑指向檔案，或要開啟檔案而路徑指向資料夾時亦同。
    /// </summary>
    NotFound = 2,

    /// <summary>
    /// 啟動程序擲出例外，例如沒有預設瀏覽器或被原則封鎖。
    /// </summary>
    Failed = 3
}
