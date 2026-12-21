namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 繪圖執行緒失效換手步驟的選項。預設啟用；停用後例外路徑與卡死偵測都不會換手，新程序仍會剔除重啟參數。
/// </summary>
/// <remarks>
/// <see cref="DesktopAppStepOptions{TOptions}.Configure" /> 在 Generic Host 建立之前呼叫，不能讀取 <see cref="DesktopApp.Services" />。
/// 沒有 <c>Replacement</c>，重啟流程不提供取代點。
/// </remarks>
public sealed class RenderFailureRecoveryStepOptions : DesktopAppStepOptions<RenderFailureRecoveryOptions> {
}
