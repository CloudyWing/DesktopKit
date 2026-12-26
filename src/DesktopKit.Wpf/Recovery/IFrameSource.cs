namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 提供判斷影格是否遺失與要求補畫所需的狀態，隔離 WebView2 控制項的內部成員與 WPF 型別。
/// </summary>
/// <remarks>
/// 所有成員都在 UI 執行緒呼叫。
/// </remarks>
internal interface IFrameSource : IDisposable {
    /// <summary>
    /// 取得控制項已收到的影格數，包含沒有呈現出來的影格。
    /// </summary>
    long ArrivedCount { get; }

    /// <summary>
    /// 取得一個值，用以指出控制項目前是否能呈現畫面。
    /// </summary>
    bool IsPresentable { get; }

    /// <summary>
    /// 影像內容改變。引數為 <see langword="true" /> 表示影格已被接受；為 <see langword="false" /> 表示目前內容無法確認。
    /// </summary>
    event Action<bool>? ContentChanged;

    /// <summary>
    /// 不等待地測試影像能否鎖定，測試後立即解除。
    /// </summary>
    /// <returns>可以鎖定時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    bool TryProbeLock();

    /// <summary>
    /// 讓擷取來源重新產生一個影格。
    /// </summary>
    void RequestRedraw();
}
