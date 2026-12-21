using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 全域未處理例外攔截步驟的選項。
/// </summary>
public sealed class ExceptionHandlerStepOptions : DesktopAppStepOptions<GlobalExceptionOptions> {
    /// <summary>
    /// 取得或設定取代預設攔截的委派。取代後入口不呼叫宿主設定，並在關閉時釋放回傳值。
    /// </summary>
    public Func<GlobalExceptionOptions, DesktopApp, IDisposable?>? Replacement { get; set; }
}
