namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 開機自動啟動無法在 <see cref="StartupSettingsSection" /> 變更時的控制來源，用來選擇元件內建的說明文字。
/// </summary>
public enum StartupDisabledBy {
    /// <summary>
    /// 使用者在 Windows 設定中停用，需要到 Windows 設定重新開啟。
    /// </summary>
    User,

    /// <summary>
    /// 由系統管理原則控制，不論原則是停用或強制啟用，都無法在 App 內變更。
    /// </summary>
    Policy
}
