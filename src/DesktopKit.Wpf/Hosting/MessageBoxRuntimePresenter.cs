using System.Windows;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 <see cref="MessageBox" /> 顯示缺少 WebView2 Runtime 的提示。
/// </summary>
internal sealed class MessageBoxRuntimePresenter : IRuntimeMissingPresenter {
    public void Show(string title, string text) {
        MessageBox.Show(text, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
