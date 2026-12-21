using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace CloudyWing.DesktopKit.Hosting.Tests.Flow;

/// <summary>
/// 測試用的 App 根元件，輸出一個固定的元素。
/// </summary>
public sealed class TestRootComponent : ComponentBase {
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder) {
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "id", "test-root");
        builder.CloseElement();
    }
}
