namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// DesktopKit 的 UI 測試支援使用的環境變數名稱預設值，供啟動流程組裝入口與桌面 UI 測試支援共用。
/// </summary>
public static class DesktopKitEnvironmentVariables {
    /// <summary>
    /// 使用者資料目錄的環境變數名稱，值為使用者資料目錄的完整路徑。
    /// </summary>
    public const string UserDataDirectory = "DESKTOPKIT_USER_DATA_DIRECTORY";

    /// <summary>
    /// 啟動完成標記的環境變數名稱，值為啟動完成標記檔的完整路徑。
    /// </summary>
    public const string StartupMarker = "DESKTOPKIT_STARTUP_MARKER";
}
