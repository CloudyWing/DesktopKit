using CloudyWing.DesktopKit.Updates;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.Updates.MudBlazor;

/// <summary>
/// 沒有輸出的啟動觸發元件，首次繪製後啟動更新服務。服務端的啟動是冪等的，WebView 重建後重複呼叫不會再次檢查。
/// </summary>
public partial class UpdateStartup : ComponentBase {
    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender) {
        if (firstRender) {
            UpdateService.Start();
        }
    }
}
