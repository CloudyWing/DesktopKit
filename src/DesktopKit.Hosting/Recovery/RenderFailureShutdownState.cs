namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 換手當下目前程序的結束狀態，決定換手流程啟動新程序、只結束程序，或等待關閉流程結束程序。
/// </summary>
internal enum RenderFailureShutdownState {
    /// <summary>
    /// 沒有結束要求。
    /// </summary>
    None,

    /// <summary>
    /// 使用者已要求結束，或關閉流程進行中，但 <c>Application.Exit</c> 的關閉流程尚未開始。
    /// </summary>
    ExitRequested,

    /// <summary>
    /// <c>Application.Exit</c> 的關閉流程已開始。
    /// </summary>
    Exiting
}
