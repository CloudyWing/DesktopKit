namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 系統匣提示文字的長度處理。
/// </summary>
internal static class TrayToolTipText {
    /// <summary>
    /// 提示文字的長度上限；<c>NotifyIcon.Text</c> 超過 127 個字元時擲出 <see cref="ArgumentException" />。
    /// </summary>
    internal const int MaxLength = 127;

    /// <summary>
    /// 把提示文字截短到 <see cref="MaxLength" /> 個 UTF-16 字元以內，不拆開代理配對。
    /// </summary>
    /// <param name="toolTip">提示文字。</param>
    /// <returns>未超過上限時為原字串，否則為截短後的字串。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="toolTip" /> 為 <see langword="null" />。</exception>
    internal static string Truncate(string toolTip) {
        ArgumentNullException.ThrowIfNull(toolTip);

        if (toolTip.Length <= MaxLength) {
            return toolTip;
        }

        int length = char.IsHighSurrogate(toolTip[MaxLength - 1]) && char.IsLowSurrogate(toolTip[MaxLength])
            ? MaxLength - 1
            : MaxLength;
        return toolTip[..length];
    }
}
