using System.Windows;

namespace CloudyWing.DesktopKit.Sample;

/// <summary>
/// 承載 Blazor 介面的 WPF 主視窗。宿主、系統匣與關閉流程由 <c>DesktopApp</c> 建立並接線。
/// </summary>
public partial class MainWindow : Window {
    /// <summary>
    /// 初始化 <see cref="MainWindow" /> 類別的新執行個體。
    /// </summary>
    public MainWindow() {
        InitializeComponent();
    }
}
