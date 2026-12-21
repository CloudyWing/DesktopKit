namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="WorkingDirectoryGuard.Apply(WorkingDirectoryOptions, Microsoft.Extensions.Logging.ILogger?)" /> 的選項。
/// </summary>
public sealed class WorkingDirectoryOptions {
    /// <summary>
    /// 取得或設定一個值，用以指出是否啟用工作目錄修正，預設為 <see langword="false" />。
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// 取得或設定應用程式的安裝目錄。
    /// </summary>
    /// <value><see langword="null" /> 時使用 <see cref="AppContext.BaseDirectory" />；App 可覆寫為其實際的安裝根目錄。</value>
    public string? ApplicationDirectory { get; set; }

    /// <summary>
    /// 取得或設定工作目錄位於安裝目錄內時改用的替代目錄。
    /// </summary>
    /// <value><see langword="null" /> 時使用使用者設定檔目錄。</value>
    public string? FallbackDirectory { get; set; }
}
