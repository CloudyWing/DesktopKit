namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="StartupRegistration" /> 的選項。
/// </summary>
public sealed class StartupRegistrationOptions {
    /// <summary>
    /// 取得或設定登錄值的名稱，必填，不可含反斜線與控制字元。
    /// </summary>
    public string ValueName { get; set; } = "";

    /// <summary>
    /// 取得或設定開機啟動時帶入的參數，例如 <c>["--start-minimized"]</c>。
    /// </summary>
    public IReadOnlyList<string> Arguments { get; set; } = [];

    /// <summary>
    /// 取得或設定要啟動的執行檔完整路徑。
    /// </summary>
    /// <value><see langword="null" /> 時使用目前處理序的執行檔路徑。</value>
    public string? ExecutablePath { get; set; }

    /// <summary>
    /// 取得或設定 MSIX 版在 manifest 宣告的 StartupTask 識別碼，只在有套件身分時由 <see cref="StartupRegistrations.Create" /> 使用。
    /// </summary>
    /// <value>預設為 <c>AppStartup</c>。</value>
    public string StartupTaskId { get; set; } = "AppStartup";
}

/// <summary>
/// 開機自動啟動的註冊狀態。
/// </summary>
public enum StartupRegistrationState {
    /// <summary>
    /// 尚未註冊。
    /// </summary>
    NotRegistered,

    /// <summary>
    /// 已註冊，命令列與目前的選項相同。
    /// </summary>
    Registered,

    /// <summary>
    /// 已註冊，但命令列與目前的選項不同，例如安裝路徑已改變；可呼叫 <see cref="StartupRegistration.TryEnable" /> 修正。
    /// </summary>
    RegisteredWithDifferentCommand,

    /// <summary>
    /// 無法判定，例如登錄值不是字串或讀取被拒絕。
    /// </summary>
    Unknown,

    /// <summary>
    /// MSIX 版的 StartupTask 已被使用者在 Windows 設定停用，App 無法以程式重新啟用，須由使用者到 Windows 設定重新開啟。
    /// </summary>
    DisabledByUser,

    /// <summary>
    /// MSIX 版的 StartupTask 被系統管理原則停用，App 無法變更。
    /// </summary>
    DisabledByPolicy,

    /// <summary>
    /// MSIX 版的 StartupTask 被系統管理原則啟用，App 無法變更。
    /// </summary>
    EnabledByPolicy
}
