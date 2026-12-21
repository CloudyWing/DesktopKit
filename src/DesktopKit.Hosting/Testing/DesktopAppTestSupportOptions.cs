using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// UI 測試支援的環境變數名稱。名稱預設與桌面 UI 測試支援套件一致，App 可覆寫。
/// </summary>
public sealed class DesktopAppTestSupportOptions {
    /// <summary>
    /// 取得或設定導向使用者資料目錄的環境變數名稱。
    /// </summary>
    /// <value>預設為 <see cref="DesktopKitEnvironmentVariables.UserDataDirectory" />。</value>
    public string UserDataDirectoryVariable { get; set; } = DesktopKitEnvironmentVariables.UserDataDirectory;

    /// <summary>
    /// 取得或設定啟動完成標記的環境變數名稱。
    /// </summary>
    /// <value>預設為 <see cref="DesktopKitEnvironmentVariables.StartupMarker" />。</value>
    public string StartupMarkerVariable { get; set; } = DesktopKitEnvironmentVariables.StartupMarker;
}
