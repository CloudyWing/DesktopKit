using System.Windows;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 存取系統剪貼簿文字的接縫，只在 UI 執行緒呼叫。
/// </summary>
internal interface IClipboardAccessor {
    void SetText(string text);

    bool ContainsText();

    string? GetText();
}

/// <summary>
/// 以 <see cref="Clipboard" /> 實作 <see cref="IClipboardAccessor" />。
/// </summary>
internal sealed class WpfClipboardAccessor : IClipboardAccessor {
    public void SetText(string text) {
        Clipboard.SetText(text);
    }

    public bool ContainsText() {
        return Clipboard.ContainsText();
    }

    public string? GetText() {
        return Clipboard.GetText();
    }
}
