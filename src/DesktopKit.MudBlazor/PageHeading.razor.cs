using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 頁面頂端的標題區，輸出標題與一句說明，標題列右側可放入附加內容（例如頁面層級的動作）。
/// </summary>
public partial class PageHeading : ComponentBase {
    /// <summary>
    /// 取得或設定頁面標題。
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Title { get; set; } = "";

    /// <summary>
    /// 取得或設定標題下方的說明；空白時不輸出。
    /// </summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>
    /// 取得或設定標題列右側的附加內容。
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }
}
