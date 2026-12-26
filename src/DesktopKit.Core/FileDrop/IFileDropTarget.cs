namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 接收檔案拖放的目標。由拖放區元件實作並登錄到 <see cref="IFileDropRegistry" />。
/// </summary>
/// <remarks>
/// 宿主可能在任何執行緒呼叫這些成員，實作需自行切換到自己的執行緒。
/// </remarks>
public interface IFileDropTarget {
    /// <summary>
    /// 判斷指定位置是否落在此目標上。
    /// </summary>
    /// <param name="xRatio">位置的水平比例，以 WebView 控制項寬度為 1。</param>
    /// <param name="yRatio">位置的垂直比例，以 WebView 控制項高度為 1。</param>
    /// <returns>位置落在此目標上則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    Task<bool> HitTestAsync(double xRatio, double yRatio);

    /// <summary>
    /// 設定是否有檔案正拖曳到此目標上方。
    /// </summary>
    /// <param name="isDragOver">有檔案拖曳在上方則為 <see langword="true" />；否則為 <see langword="false" />。</param>
    Task SetDragOverAsync(bool isDragOver);

    /// <summary>
    /// 接收放開在此目標上的內容。
    /// </summary>
    /// <param name="data">拖放內容。</param>
    Task DropAsync(FileDropData data);
}
