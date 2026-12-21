using CloudyWing.DesktopKit.Core;
using MudBlazor;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// <see cref="StatusKind" /> 的 MudBlazor 擴充方法。
/// </summary>
public static class StatusKindExtensions {
    /// <summary>
    /// 把 <see cref="StatusKind" /> 對應到 MudBlazor 的 <see cref="Severity" />，供 Snackbar 與警示元件統一使用。
    /// </summary>
    /// <param name="kind">狀態類別。</param>
    /// <returns>對應的嚴重度；未定義的值對應為 <see cref="Severity.Info" />。</returns>
    public static Severity ToSeverity(this StatusKind kind) {
        return kind switch {
            StatusKind.Success => Severity.Success,
            StatusKind.Warning => Severity.Warning,
            StatusKind.Error => Severity.Error,
            _ => Severity.Info
        };
    }
}
