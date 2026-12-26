namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// <see cref="ShellExternalLauncher" /> 的選項。
/// </summary>
public sealed class ExternalLauncherOptions {
    /// <summary>
    /// 取得或設定允許開啟的網址協定。
    /// </summary>
    /// <value>
    /// 只能是 <c>http</c> 與 <c>https</c> 的非空子集（不分大小寫），預設兩者皆允許；App 要限縮為只允許 https 時設為 <c>["https"]</c>。
    /// 不開放其他協定：交給系統 shell 開啟任意協定有啟動任意程式的風險。不合法的值在建構 <see cref="ShellExternalLauncher" /> 時擲出 <see cref="ArgumentException" />。
    /// </value>
    public IReadOnlyCollection<string> AllowedUrlSchemes { get; set; } = ["http", "https"];

    /// <summary>
    /// 取得或設定允許以 <c>OpenFileAsync</c> 開啟的副檔名。
    /// </summary>
    /// <value>
    /// 每一項含前置點（例如 <c>.txt</c>），比對不分大小寫；預設為空，任何檔案都不開啟。
    /// 可執行與腳本類的副檔名（例如 <c>.exe</c>、<c>.bat</c>、<c>.ps1</c>、<c>.lnk</c>）不可放入。
    /// 只列出已知的類型，清單中其他副檔名開啟時的風險由 App 判斷。
    /// 不合法的值在建構 <see cref="ShellExternalLauncher" /> 時擲出 <see cref="ArgumentException" />。
    /// </value>
    public IReadOnlyCollection<string> AllowedFileExtensions { get; set; } = [];
}
