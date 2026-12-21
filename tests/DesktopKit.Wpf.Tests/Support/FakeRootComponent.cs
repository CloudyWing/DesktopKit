using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace CloudyWing.DesktopKit.Wpf.Tests.Support;

/// <summary>
/// 供宿主選項驗證使用的空白根元件，測試不會真的渲染它。
/// </summary>
internal sealed class FakeRootComponent : IComponent {
    public void Attach(RenderHandle renderHandle) {
    }

    public Task SetParametersAsync(ParameterView parameters) {
        return Task.CompletedTask;
    }
}
