namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 登錄 <see cref="IPromptPresenter" /> 的介面，由顯示提示的橋接元件在初始化時呼叫。
/// </summary>
public interface IPromptPresenterRegistry {
    /// <summary>
    /// 登錄 presenter，並成為作用中的 presenter。
    /// </summary>
    /// <param name="presenter">要登錄的 presenter。</param>
    /// <returns>釋放時登出的登錄物件；登出時，等待該 presenter 的對話框呼叫會回傳 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="presenter" /> 為 <see langword="null" />。</exception>
    IDisposable Attach(IPromptPresenter presenter);

    /// <summary>
    /// 登出目前全部的登錄物件，等待這些 presenter 的對話框呼叫會回傳 <see langword="false" />。
    /// </summary>
    /// <remarks>
    /// 之後才登錄的 presenter 不受影響；已登出的登錄物件再次釋放不會出錯。
    /// 供宿主在重建 WebView 時使用，不依賴 WebView 內的元件是否被正常釋放。
    /// </remarks>
    void DetachAll();
}
