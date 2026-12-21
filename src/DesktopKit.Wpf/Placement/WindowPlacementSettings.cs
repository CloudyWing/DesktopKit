using System.IO;
using System.Text.Json.Serialization;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 視窗位置檔的內容。座標一律是實體像素的螢幕座標，版本欄位由設定檔版本管理負責，不在此型別。
/// </summary>
internal sealed class WindowPlacementSettings {
    /// <summary>
    /// 取得或設定一般狀態下視窗外框左邊的螢幕座標（實體像素）。
    /// </summary>
    [JsonPropertyName("Left")]
    public int? Left { get; set; }

    /// <summary>
    /// 取得或設定一般狀態下視窗外框上邊的螢幕座標（實體像素）。
    /// </summary>
    [JsonPropertyName("Top")]
    public int? Top { get; set; }

    /// <summary>
    /// 取得或設定一般狀態下視窗外框的寬度（實體像素）。
    /// </summary>
    [JsonPropertyName("Width")]
    public int? Width { get; set; }

    /// <summary>
    /// 取得或設定一般狀態下視窗外框的高度（實體像素）。
    /// </summary>
    [JsonPropertyName("Height")]
    public int? Height { get; set; }

    /// <summary>
    /// 取得或設定儲存當時視窗的 DPI，0 表示未知。
    /// </summary>
    [JsonPropertyName("Dpi")]
    public int Dpi { get; set; }

    /// <summary>
    /// 取得或設定一個值，用以指出視窗是否為最大化狀態。
    /// </summary>
    [JsonPropertyName("IsMaximized")]
    public bool IsMaximized { get; set; }
}

/// <summary>
/// <see cref="WindowPlacementTracker" /> 的選項。
/// </summary>
public sealed class WindowPlacementOptions {
    /// <summary>
    /// 取得或設定位置檔的檔名，相對於原子檔案儲存的根目錄，預設為 <c>window.json</c>。多視窗的 App 以不同檔名各建立一個追蹤器。
    /// </summary>
    public string FileName { get; set; } = "window.json";

    /// <summary>
    /// 取得或設定位置變更之後延遲儲存的時間（防抖），不得為負，且不得超過約 49.7 天，預設為 1 秒。
    /// </summary>
    public TimeSpan SaveDelay { get; set; } = TimeSpan.FromSeconds(1);

    internal void Validate() {
        if (string.IsNullOrWhiteSpace(FileName) || Path.IsPathRooted(FileName)) {
            throw new ArgumentException("位置檔的檔名不可為空白，也不可為絕對路徑。", nameof(FileName));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(SaveDelay, TimeSpan.Zero, nameof(SaveDelay));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(SaveDelay, TimerLimits.Max, nameof(SaveDelay));
    }
}
