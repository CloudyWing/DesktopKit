using Velopack;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// Velopack 掛鉤步驟的選項。入口在 <see cref="DesktopApp.Attach" /> 內執行這個步驟。
/// </summary>
public sealed class VelopackStepOptions {
    /// <summary>
    /// 取得或設定一個值，用以指出是否執行這個步驟。
    /// </summary>
    /// <value>預設為 <see langword="true" />。</value>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 取得或設定調整 <see cref="VelopackApp" /> 的委派。入口先套用「啟動時不自動套用更新」，
    /// 再呼叫這個委派，最後呼叫 <c>Run()</c>。
    /// </summary>
    public Action<VelopackApp>? Configure { get; set; }

    /// <summary>
    /// 取得或設定取代整個 Velopack 呼叫的委派；有值時入口不呼叫 <see cref="VelopackApp" />，也不呼叫 <see cref="Configure" />，
    /// 也不使用 <see cref="StartupRegistrationValueName" />。
    /// </summary>
    public Action? Replacement { get; set; }

    /// <summary>
    /// 取得或設定 <c>StartupRegistration</c> 使用的 <c>Run</c> 登錄值名稱。有值時，入口在 Velopack 解除安裝前刪除此值，
    /// 且只在值指向目前執行檔時刪除。
    /// </summary>
    /// <remarks>
    /// 只清除執行解除安裝的使用者的登錄值。以 <see cref="Replacement" /> 接手 Velopack 呼叫，或以
    /// <c>StartupRegistrationOptions.ExecutablePath</c> 指向其他執行檔的 App，不使用此選項，
    /// 自行在解除安裝掛鉤呼叫 <c>StartupRegistration.TryDisableIfMatchesExecutable()</c>。
    /// </remarks>
    /// <value>預設為 <see langword="null" />，不清除。不可為空白，也不可含反斜線或控制字元。</value>
    public string? StartupRegistrationValueName { get; set; }
}
