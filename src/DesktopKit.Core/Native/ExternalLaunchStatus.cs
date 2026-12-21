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
    /// 目標不符合規則而被拒絕，例如網址不合法、協定不被允許、含帳號密碼，或路徑不是完整路徑。
    /// </summary>
    Rejected = 1,

    /// <summary>
    /// 資料夾不存在，或路徑指向檔案。
    /// </summary>
    NotFound = 2,

    /// <summary>
    /// 啟動程序擲出例外，例如沒有預設瀏覽器或被原則封鎖。
    /// </summary>
    Failed = 3
}
