namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 重建流程所需的 WebView 操作，讓流程可在不建立 <c>BlazorWebView</c> 的情況下驗證。
/// </summary>
/// <typeparam name="TView">代表一個 WebView 控制項的型別。</typeparam>
internal interface IWebViewSurface<TView>
    where TView : class {
    /// <summary>
    /// 取得目前使用中的控制項。
    /// </summary>
    TView Current { get; }

    /// <summary>
    /// 取得 UI 執行緒是否已開始關閉。由背景執行緒呼叫。
    /// </summary>
    bool IsUiShutdownStarted { get; }

    /// <summary>
    /// 在控制項的 Blazor 範圍內讀取目前路由（<c>NavigationManager.ToBaseRelativePath</c>，含 query）。
    /// </summary>
    /// <returns>路由字串；控制項尚未執行 Blazor 時為 <see langword="null" />。</returns>
    Task<string?> CaptureRouteAsync(TView view);

    /// <summary>
    /// 建立新控制項並加入與舊控制項相同的容器，成為使用中的控制項。
    /// </summary>
    TView CreateAndAttachNew();

    /// <summary>
    /// 移除 <see cref="CreateAndAttachNew" /> 擲出例外時留下的半成品。
    /// </summary>
    void RemoveHalfBuilt();

    /// <summary>
    /// 隱藏舊控制項，但仍保留在視覺樹內，釋放需要控制項仍可回應。
    /// </summary>
    void Collapse(TView view);

    /// <summary>
    /// 強制登出舊控制項內登錄的提示 presenter，使等待中的對話框回傳 <see langword="false" />。
    /// </summary>
    void DetachPrompts();

    /// <summary>
    /// 正常釋放控制項。
    /// </summary>
    ValueTask DisposeAsync(TView view);

    /// <summary>
    /// 強制釋放控制項底層的 WebView2 控制項。
    /// </summary>
    /// <returns>找不到可釋放的底層控制項時為 <see langword="false" />。</returns>
    bool ForceDispose(TView view);

    /// <summary>
    /// 把控制項自視覺樹移除。
    /// </summary>
    void Remove(TView view);

    /// <summary>
    /// 把工作派送到控制項的 renderer。
    /// </summary>
    /// <returns>工作已執行時為 <see langword="true" />；Blazor 尚未執行時為 <see langword="false" />。</returns>
    Task<bool> TryDispatchAsync(TView view, Action<IServiceProvider> work);

    /// <summary>
    /// 判斷控制項是否仍是使用中的控制項且視窗未關閉。
    /// </summary>
    bool IsTargetValid(TView view);

    /// <summary>
    /// 讀取螢幕數量與畫面緩衝區狀態。只在 UI 執行緒呼叫。
    /// </summary>
    WebViewRebuildEnvironment ReadEnvironment(TView view);

    /// <summary>
    /// 把探測投遞到 UI 執行緒，不等待執行。由背景執行緒呼叫。
    /// </summary>
    /// <returns>UI 執行緒已開始關閉、沒有投遞時為 <see langword="false" />。</returns>
    bool TryPostProbe(Action callback);
}
