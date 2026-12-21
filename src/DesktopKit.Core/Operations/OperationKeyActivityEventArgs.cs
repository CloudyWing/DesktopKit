namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 提供 <see cref="IOperationKeyMonitor.KeyActivityChanged" /> 事件的資料。
/// </summary>
public sealed class OperationKeyActivityEventArgs : EventArgs {
    /// <summary>
    /// 初始化 <see cref="OperationKeyActivityEventArgs" /> 類別的新執行個體。
    /// </summary>
    /// <param name="key">狀態改變的鍵。</param>
    /// <param name="isActive">該鍵的作業數是否由 0 變為 1 以上。</param>
    /// <exception cref="ArgumentException"><paramref name="key" /> 為 <see langword="null" />、空字串或只有空白字元。</exception>
    public OperationKeyActivityEventArgs(string key, bool isActive) {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        Key = key;
        IsActive = isActive;
    }

    /// <summary>
    /// 取得狀態改變的鍵。
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// 取得一個值，用以指出該鍵的作業數是否由 0 變為 1 以上。
    /// </summary>
    /// <value>由 0 變為 1 以上為 <see langword="true" />，由 1 以上變為 0 為 <see langword="false" />。</value>
    public bool IsActive { get; }
}
