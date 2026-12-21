using System.Globalization;
using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 語言切換後更新 UI 執行緒的基底 <see cref="CultureInfo.CurrentUICulture" />，使不經 DesktopKit 文字查詢的
/// <c>ResourceManager</c> 呼叫在之後新排入的作業取得新語言。不設定 <see cref="CultureInfo.CurrentCulture" />。
/// </summary>
internal sealed class UICultureThreadSync : IDisposable {
    private readonly IUICultureService service;
    private readonly Action<Action> postToUIThread;

    public UICultureThreadSync(IUICultureService service, Action<Action> postToUIThread) {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(postToUIThread);

        this.service = service;
        this.postToUIThread = postToUIThread;
        service.CultureChanged += OnCultureChanged;
    }

    public void Dispose() {
        service.CultureChanged -= OnCultureChanged;
    }

    private void OnCultureChanged(object? sender, EventArgs e) {
        CultureInfo effective = service.EffectiveCulture;

        // 不讓呼叫端的 ExecutionContext 流到 UI 執行緒的排程項目，否則委派內設定的值會隨該內容還原。
        using (ExecutionContext.SuppressFlow()) {
            postToUIThread(() => CultureInfo.CurrentUICulture = effective);
        }
    }
}
