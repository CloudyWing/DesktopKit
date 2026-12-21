namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 提供 <see cref="SingleInstanceCoordinator.ActivationRequested" /> 事件的資料。
/// </summary>
public sealed class ActivationRequestedEventArgs : EventArgs {
    internal ActivationRequestedEventArgs(IReadOnlyList<string> arguments, bool isTruncated) {
        Arguments = arguments;
        IsTruncated = isTruncated;
    }

    /// <summary>
    /// 取得第二個執行個體傳來的命令列參數，不含執行檔路徑，沒有參數時為空清單。
    /// </summary>
    /// <remarks>
    /// 參數是同一使用者的其他處理序也可以送出的輸入，屬不受信任的輸入，使用前必須驗證。
    /// </remarks>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>
    /// 取得一個值，用以指出傳遞時是否因超過個數或位元組上限而被截斷。
    /// </summary>
    public bool IsTruncated { get; }
}
