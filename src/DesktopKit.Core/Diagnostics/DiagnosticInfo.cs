using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 組成與格式化供問題排查使用的診斷資訊。
/// </summary>
public static class DiagnosticInfo {
    /// <summary>
    /// 建立預設的診斷欄位，依序為版本、作業系統、.NET 版本與記錄資料夾。
    /// </summary>
    /// <param name="version">應用程式版本。</param>
    /// <param name="logDirectory">記錄資料夾路徑；為 <see langword="null" /> 或空白時不含記錄資料夾欄位。</param>
    /// <returns>診斷欄位清單。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="version" /> 為 <see langword="null" />。</exception>
    public static IReadOnlyList<DiagnosticItem> CreateDefault(string version, string? logDirectory) {
        ArgumentNullException.ThrowIfNull(version);

        List<DiagnosticItem> items = [
            new() { Label = DiagnosticTexts.Version, Value = version },
            new() { Label = DiagnosticTexts.OperatingSystem, Value = RuntimeInformation.OSDescription },
            new() { Label = DiagnosticTexts.DotNetVersion, Value = RuntimeInformation.FrameworkDescription }
        ];

        if (!string.IsNullOrWhiteSpace(logDirectory)) {
            items.Add(new() { Label = DiagnosticTexts.LogDirectory, Value = logDirectory });
        }

        return items;
    }

    /// <summary>
    /// 把診斷欄位格式化為每列一個欄位的文字，格式為「欄位名稱: 內容」。
    /// </summary>
    /// <param name="items">診斷欄位。</param>
    /// <returns>以換行連接的文字，結尾不加換行；沒有欄位時為空字串。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="items" /> 為 <see langword="null" />。</exception>
    public static string Format(IEnumerable<DiagnosticItem> items) {
        ArgumentNullException.ThrowIfNull(items);

        return string.Join(Environment.NewLine, items.Select(item => $"{item.Label}: {item.Value}"));
    }
}
