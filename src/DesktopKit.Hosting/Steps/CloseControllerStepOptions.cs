using CloudyWing.DesktopKit.Wpf;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 關閉流程步驟的選項。<see cref="WindowCloseOptions.BusyCoordinator" /> 預設為服務容器中的忙碌協調器，
/// <see cref="WindowCloseOptions.NoticeTitle" /> 預設為 <see cref="DesktopAppOptions.DisplayName" />（空白時為 <see cref="DesktopAppOptions.AppId" />）。
/// </summary>
public sealed class CloseControllerStepOptions : DesktopAppStepOptions<WindowCloseOptions> {
}
