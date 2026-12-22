namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 關閉流程所需的視窗操作，讓狀態機可在不建立 <c>Window</c> 的情況下驗證。實作必須自行處理執行緒，
/// 因為關閉前的非同步作業完成後，會在 UI 執行緒以外的執行緒呼叫 <see cref="Show" />、<see cref="ShowNotice" /> 與 <see cref="RequestClose" />。
/// </summary>
internal interface ICloseSurface {
    void Hide();

    void Show();

    /// <summary>
    /// 要求視窗再關閉一次。
    /// </summary>
    void RequestClose();

    /// <summary>
    /// 在目前的處理結束之後，於視窗所屬的 UI 執行緒執行動作。<c>Window.Closing</c> 處理期間不能呼叫 <see cref="Show" />，
    /// 還原視窗與通知因此一律經由這個方法延後。
    /// </summary>
    void Post(Action action);

    /// <summary>
    /// 通知使用者，不應阻塞呼叫端。<paramref name="title" /> 為 <see langword="null" /> 時沒有標題。
    /// </summary>
    void ShowNotice(string message, string? title);
}
