using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 啟用要求步驟的選項：第二個執行個體要求啟用時，入口預設還原主視窗。
/// </summary>
public sealed class ActivationStepOptions {
    /// <summary>
    /// 取得或設定一個值，用以指出是否訂閱單一執行個體的啟用要求。
    /// </summary>
    /// <value>預設為 <see langword="true" />。</value>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// 取得或設定取代預設還原主視窗的委派；<see cref="DesktopApp.ActivationRequested" /> 仍照常觸發。
    /// </summary>
    public Action<ActivationRequestedEventArgs, DesktopApp>? Replacement { get; set; }
}
