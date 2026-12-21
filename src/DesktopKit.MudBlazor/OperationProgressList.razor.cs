using CloudyWing.DesktopKit.Core;
using Microsoft.AspNetCore.Components;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 列出進行中的具名作業，每筆顯示名稱、進度與取消按鈕，沒有作業時顯示空狀態。
/// 需要 <c>AddDesktopKitBusyCoordinator</c> 註冊的 <see cref="IOperationTracker" />。
/// </summary>
public partial class OperationProgressList : ComponentBase, IDisposable {
    /// <summary>
    /// 取得或設定取消按鈕的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? CancelText { get; set; }

    /// <summary>
    /// 取得或設定已要求取消、等待作業結束時按鈕顯示的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? CancellingText { get; set; }

    /// <summary>
    /// 取得或設定進度不確定時顯示的文字。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? IndeterminateText { get; set; }

    /// <summary>
    /// 取得或設定沒有作業時顯示的文字，設定 <see cref="EmptyContent" /> 時不使用。
    /// </summary>
    /// <value>為 <see langword="null" /> 時使用語系資源的預設文字。</value>
    [Parameter]
    public string? EmptyText { get; set; }

    /// <summary>
    /// 取得或設定沒有作業時顯示的內容，取代 <see cref="EmptyText" />。
    /// </summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    private string ResolvedCancelText => CancelText ?? OperationTexts.CancelText;

    private string ResolvedCancellingText => CancellingText ?? OperationTexts.CancellingText;

    private string ResolvedIndeterminateText => IndeterminateText ?? OperationTexts.IndeterminateText;

    private string ResolvedEmptyText => EmptyText ?? OperationTexts.EmptyText;

    /// <inheritdoc />
    public void Dispose() {
        Tracker.ActivityChanged -= OnActivityChanged;
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc />
    protected override void OnInitialized() {
        Tracker.ActivityChanged += OnActivityChanged;
    }

    private void Cancel(Guid operationId) {
        Tracker.TryCancel(operationId);
    }

    private void OnActivityChanged(object? sender, EventArgs e) {
        _ = InvokeAsync(StateHasChanged);
    }
}
