using Microsoft.AspNetCore.Components.Routing;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// <see cref="AppLayout" /> 側邊導覽的一個項目。
/// </summary>
public sealed record AppNavItem {
    /// <summary>
    /// 取得導覽項目顯示的文字。
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// 取得導覽目標的路徑，由 App 負責提供有效的路由。
    /// </summary>
    public required string Href { get; init; }

    /// <summary>
    /// 取得項目前方的圖示，使用 MudBlazor 的 SVG 圖示字串。
    /// </summary>
    /// <value>
    /// <see langword="null" /> 表示不顯示圖示。
    /// </value>
    public string? Icon { get; init; }

    /// <summary>
    /// 取得判斷項目是否為目前頁面的比對方式。
    /// </summary>
    /// <value>
    /// 預設為前綴比對。
    /// </value>
    public NavLinkMatch Match { get; init; } = NavLinkMatch.Prefix;

    /// <summary>
    /// 取得一個值，用以指出項目是否停用。
    /// </summary>
    /// <value>
    /// 停用的項目不能點擊，預設為 <see langword="false" />。
    /// </value>
    public bool Disabled { get; init; }
}
