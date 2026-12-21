using Microsoft.Web.WebView2.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// WebView 權限請求中處理常式會讀寫的部分，與 <see cref="CoreWebView2PermissionRequestedEventArgs" /> 分離，供單元測試驗證。
/// </summary>
internal interface IWebViewPermissionRequest {
    /// <summary>
    /// 取得請求的權限種類。
    /// </summary>
    CoreWebView2PermissionKind Kind { get; }

    /// <summary>
    /// 設定這次的決定是否寫入 WebView2 的設定檔。
    /// </summary>
    bool SavesInProfile { set; }

    /// <summary>
    /// 設定這次請求的結果。
    /// </summary>
    CoreWebView2PermissionState State { set; }

    /// <summary>
    /// 設定是否由處理常式負責這次請求，<see langword="true" /> 時 WebView2 不再顯示預設提示。
    /// </summary>
    bool Handled { set; }
}

/// <summary>
/// 以 <see cref="CoreWebView2PermissionRequestedEventArgs" /> 實作 <see cref="IWebViewPermissionRequest" />。
/// </summary>
internal sealed class CoreWebView2PermissionRequest : IWebViewPermissionRequest {
    private readonly CoreWebView2PermissionRequestedEventArgs args;

    public CoreWebView2PermissionRequest(CoreWebView2PermissionRequestedEventArgs args) {
        this.args = args;
    }

    public CoreWebView2PermissionKind Kind => args.PermissionKind;

    public bool SavesInProfile {
        set => args.SavesInProfile = value;
    }

    public CoreWebView2PermissionState State {
        set => args.State = value;
    }

    public bool Handled {
        set => args.Handled = value;
    }
}

/// <summary>
/// 套用 WebView 權限請求的處理流程：不論哪一步擲出例外，都維持拒絕並由處理常式接手，不讓 WebView2 顯示預設提示。
/// </summary>
internal static class WebViewPermissionRequestHandler {
    /// <summary>
    /// 先設定為拒絕並接手請求，再依 <paramref name="allowed" /> 決定結果。
    /// </summary>
    /// <remarks>
    /// <see cref="IWebViewPermissionRequest.SavesInProfile" /> 先單獨設定，使允許清單隨 App 設定即時生效，不被舊決定繞過；
    /// 該屬性在不支援的 WebView2 Runtime 上可能擲出例外，此時只記錄，仍然接著拒絕並接手請求。
    /// </remarks>
    /// <param name="request">權限請求。</param>
    /// <param name="allowed">App 允許的權限。</param>
    /// <param name="onSaveFailed">設定 <see cref="IWebViewPermissionRequest.SavesInProfile" /> 擲出例外時呼叫。</param>
    /// <param name="onFailed">決定或寫入結果擲出例外時呼叫，此時已盡可能維持拒絕。</param>
    /// <param name="onDecided">決定完成時呼叫，參數為權限種類與結果的名稱。</param>
    internal static void Apply(
        IWebViewPermissionRequest request,
        WebViewPermissions allowed,
        Action<Exception> onSaveFailed,
        Action<Exception> onFailed,
        Action<string, string> onDecided
    ) {
        try {
            request.SavesInProfile = false;
        } catch (Exception exception) {
            onSaveFailed(exception);
        }

        try {
            request.State = CoreWebView2PermissionState.Deny;
            request.Handled = true;

            CoreWebView2PermissionKind kind = request.Kind;
            CoreWebView2PermissionState state = WebViewPermissionPolicy.Decide(kind, allowed);
            request.State = state;
            onDecided(kind.ToString(), state.ToString());
        } catch (Exception exception) {
            onFailed(exception);
        }
    }
}
