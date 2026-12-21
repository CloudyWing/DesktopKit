namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 啟動流程中一個步驟的共同選項：是否啟用，以及在步驟執行當下調整該步驟選項的委派。
/// </summary>
/// <typeparam name="TOptions">該步驟使用的選項型別。</typeparam>
public abstract class DesktopAppStepOptions<TOptions> where TOptions : class, new() {
    /// <summary>
    /// 初始化 <see cref="DesktopAppStepOptions{TOptions}" /> 類別的新執行個體，只供套件內的步驟選項類別繼承。
    /// </summary>
    private protected DesktopAppStepOptions() {
    }

    /// <summary>
    /// 取得或設定一個值，用以指出是否執行這個步驟。
    /// </summary>
    /// <value>預設為 <see langword="true" />。</value>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 取得或設定在步驟執行當下、入口設定完預設值之後呼叫的委派，用於調整該步驟的選項。
    /// </summary>
    public Action<TOptions, DesktopApp>? Configure { get; set; }
}
