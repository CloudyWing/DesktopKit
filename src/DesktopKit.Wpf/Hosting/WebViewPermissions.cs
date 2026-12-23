namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 網頁可以向 WebView 要求、並由 App 允許的權限。
/// </summary>
/// <remarks>
/// 這個列舉只涵蓋已知的權限種類，WebView2 日後新增或無法辨識的種類一律被拒絕。
/// </remarks>
[Flags]
public enum WebViewPermissions {
    /// <summary>
    /// 不允許任何權限。
    /// </summary>
    None = 0,

    /// <summary>
    /// 麥克風。
    /// </summary>
    Microphone = 1,

    /// <summary>
    /// 攝影機。
    /// </summary>
    Camera = 2,

    /// <summary>
    /// 地理位置。
    /// </summary>
    Geolocation = 4,

    /// <summary>
    /// 通知。
    /// </summary>
    Notifications = 8,

    /// <summary>
    /// 其他感測器，例如加速度計與陀螺儀。
    /// </summary>
    OtherSensors = 16,

    /// <summary>
    /// 讀取剪貼簿。
    /// </summary>
    ClipboardRead = 32,

    /// <summary>
    /// 自動下載多個檔案。
    /// </summary>
    MultipleAutomaticDownloads = 64,

    /// <summary>
    /// 讀寫檔案。
    /// </summary>
    FileReadWrite = 128,

    /// <summary>
    /// 自動播放媒體。
    /// </summary>
    Autoplay = 256,

    /// <summary>
    /// 讀取本機安裝的字型。
    /// </summary>
    LocalFonts = 512,

    /// <summary>
    /// 傳送 MIDI 系統專用訊息。
    /// </summary>
    MidiSystemExclusiveMessages = 1024,

    /// <summary>
    /// 管理多個視窗與螢幕。
    /// </summary>
    WindowManagement = 2048,

    /// <summary>
    /// 要求持久儲存空間。
    /// </summary>
    PersistentStorage = 4096,

    /// <summary>
    /// 存取區域網路上的裝置與服務，不含本機。
    /// </summary>
    LocalNetwork = 8192,

    /// <summary>
    /// 存取本機的網路服務，例如 <c>localhost</c>、<c>127.0.0.1</c> 與 <c>::1</c>。
    /// </summary>
    LoopbackNetwork = 16384
}
