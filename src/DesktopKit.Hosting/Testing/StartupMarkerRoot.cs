using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 包住 App 根元件的包裝根元件：第一次 after-render 時寫入啟動完成標記。
/// </summary>
/// <typeparam name="TRoot">App 的根元件型別。</typeparam>
internal sealed class StartupMarkerRoot<TRoot> : IComponent, IHandleAfterRender where TRoot : IComponent {
    private readonly StartupMarkerWriter writer;
    private RenderHandle renderHandle;
    private bool isFirstRender = true;

    public StartupMarkerRoot(StartupMarkerWriter writer) {
        this.writer = writer;
    }

    public void Attach(RenderHandle renderHandle) {
        this.renderHandle = renderHandle;
    }

    public Task SetParametersAsync(ParameterView parameters) {
        renderHandle.Render(BuildRenderTree);
        return Task.CompletedTask;
    }

    public Task OnAfterRenderAsync() {
        if (isFirstRender) {
            isFirstRender = false;
            writer.TryWrite(typeof(TRoot));
        }

        return Task.CompletedTask;
    }

    private static void BuildRenderTree(RenderTreeBuilder builder) {
        builder.OpenComponent<TRoot>(0);
        builder.CloseComponent();
    }
}
