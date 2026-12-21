using global::MudBlazor;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace CloudyWing.DesktopKit.MudBlazor;

// 設定區塊共用的卡片外框。Razor 的標籤只會解析 public 元件，內部共用外框因此以產生 RenderFragment 的方式提供。
internal static class SettingsSectionCard {
    public static RenderFragment Create(string title, string description, bool saving, string? errorText, RenderFragment? content) {
        return builder => {
            builder.OpenComponent<MudPaper>(0);
            builder.AddAttribute(1, nameof(MudPaper.Elevation), 0);
            builder.AddAttribute(2, nameof(MudPaper.Outlined), true);
            builder.AddAttribute(3, nameof(MudPaper.Class), "content-card");
            builder.AddAttribute(4, nameof(MudPaper.ChildContent), (RenderFragment)(card => BuildCardContent(card, title, description, saving, errorText, content)));
            builder.CloseComponent();
        };
    }

    private static void BuildCardContent(RenderTreeBuilder builder, string title, string description, bool saving, string? errorText, RenderFragment? content) {
        AddText(builder, 0, title, Typo.h6, null);
        AddText(builder, 10, description, Typo.body2, "mud-text-secondary");
        builder.AddContent(20, content);

        if (saving) {
            builder.OpenElement(30, "div");
            builder.AddAttribute(31, "class", "dk-saving-indicator");
            builder.AddAttribute(32, "role", "status");
            builder.OpenComponent<MudProgressLinear>(33);
            builder.AddAttribute(34, nameof(MudProgressLinear.Indeterminate), true);
            builder.AddAttribute(35, nameof(MudProgressLinear.Color), Color.Primary);
            builder.CloseComponent();
            AddText(builder, 36, SettingsTexts.SavingText, Typo.caption, "mud-text-secondary");
            builder.CloseElement();
        }

        if (!string.IsNullOrWhiteSpace(errorText)) {
            builder.OpenComponent<MudAlert>(50);
            builder.AddAttribute(51, nameof(MudAlert.Severity), Severity.Error);
            builder.AddAttribute(52, nameof(MudAlert.Variant), Variant.Outlined);
            builder.AddAttribute(53, nameof(MudAlert.Dense), true);
            builder.AddAttribute(54, nameof(MudAlert.ChildContent), (RenderFragment)(alert => alert.AddContent(0, errorText)));
            builder.CloseComponent();
        }
    }

    private static void AddText(RenderTreeBuilder builder, int sequence, string text, Typo typo, string? cssClass) {
        builder.OpenComponent<MudText>(sequence);
        builder.AddAttribute(sequence + 1, nameof(MudText.Typo), typo);
        if (cssClass is not null) {
            builder.AddAttribute(sequence + 2, nameof(MudText.Class), cssClass);
        }

        builder.AddAttribute(sequence + 3, nameof(MudText.ChildContent), (RenderFragment)(label => label.AddContent(0, text)));
        builder.CloseComponent();
    }
}
