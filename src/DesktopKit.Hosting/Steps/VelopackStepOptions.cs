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
    /// 取得或設定取代整個 Velopack 呼叫的委派；有值時入口不呼叫 <see cref="VelopackApp" />，也不呼叫 <see cref="Configure" />。
    /// </summary>
    public Action? Replacement { get; set; }
}
