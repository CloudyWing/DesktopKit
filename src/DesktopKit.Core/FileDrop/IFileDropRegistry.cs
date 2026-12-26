namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 登錄 <see cref="IFileDropTarget" /> 的介面。宿主在有目標登錄時才接收檔案拖放。
/// </summary>
/// <remarks>
/// 一個服務容器只支援一個宿主接收拖放。
/// </remarks>
public interface IFileDropRegistry {
    /// <summary>
    /// 取得目前登錄的目標快照。
    /// </summary>
    IReadOnlyList<IFileDropTarget> Targets { get; }

    /// <summary>
    /// 在登錄的目標增減後引發，可能在任何執行緒引發。
    /// </summary>
    event EventHandler? TargetsChanged;

    /// <summary>
    /// 登錄目標。
    /// </summary>
    /// <param name="target">要登錄的目標。</param>
    /// <returns>釋放時登出的登錄物件；重複釋放不會出錯。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="target" /> 為 <see langword="null" />。</exception>
    IDisposable Attach(IFileDropTarget target);

    /// <summary>
    /// 登出目前全部的目標。
    /// </summary>
    /// <remarks>
    /// 之後才登錄的目標不受影響。供宿主在重建 WebView 時使用，不依賴 WebView 內的元件是否被正常釋放。
    /// </remarks>
    void DetachAll();
}
