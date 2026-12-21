using System.Globalization;
using CloudyWing.DesktopKit.Core;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 放在 AppBar 的忙碌指示，有作業進行中時顯示轉圈圖示與作業名稱（一個作業）或作業筆數（兩個以上）。
/// 容器沒有註冊 <see cref="IOperationTracker" />（需要 <c>AddDesktopKitBusyCoordinator</c>）時不輸出任何內容。
/// 只持有獨佔租約而沒有作業進行中時不顯示。
/// </summary>
public partial class BusyIndicator : ComponentBase, IDisposable {
    private IOperationTracker? tracker;

    /// <summary>
    /// 取得或設定只有未具名作業進行中時顯示的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? UnnamedText { get; set; }

    /// <summary>
    /// 取得或設定兩個以上作業進行中時顯示的文字格式，<c>{0}</c> 代入作業筆數。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? MultipleTextFormat { get; set; }

    private string ResolvedUnnamedText => UnnamedText ?? OperationTexts.UnnamedText;

    private string MultipleTextFormatText => MultipleTextFormat ?? OperationTexts.MultipleTextFormat;

    private string? Text {
        get {
            if (tracker is null) {
                return null;
            }

            OperationActivity activity = tracker.GetActivity();
            if (activity.ActiveOperationCount == 0) {
                return null;
            }

            if (activity.ActiveOperationCount >= 2) {
                return string.Format(CultureInfo.CurrentCulture, MultipleTextFormatText, activity.ActiveOperationCount);
            }

            return activity.TrackedOperations.Count == 1 ? activity.TrackedOperations[0].DisplayName : ResolvedUnnamedText;
        }
    }

    /// <inheritdoc />
    public void Dispose() {
        if (tracker is not null) {
            tracker.ActivityChanged -= OnActivityChanged;
        }

        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        tracker = Services.GetService(typeof(IOperationTracker)) as IOperationTracker;
        if (tracker is not null) {
            tracker.ActivityChanged += OnActivityChanged;
        }
    }

    private void OnActivityChanged(object? sender, EventArgs e) {
        _ = InvokeAsync(StateHasChanged);
    }
}
