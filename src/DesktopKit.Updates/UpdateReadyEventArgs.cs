namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 新版本下載完成時的事件資料。
/// </summary>
public sealed class UpdateReadyEventArgs : EventArgs {
    /// <summary>
    /// 初始化 <see cref="UpdateReadyEventArgs" /> 類別的新執行個體。
    /// </summary>
    /// <param name="version">已就緒的新版本。</param>
    public UpdateReadyEventArgs(string version) {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        Version = version;
    }

    /// <summary>
    /// 取得已就緒的新版本。
    /// </summary>
    public string Version { get; }
}
