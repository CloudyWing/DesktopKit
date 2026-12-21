using System.Diagnostics;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 啟動系統 shell 的接縫，測試以假的實作取代。
/// </summary>
internal interface IShellProcessStarter {
    void Start(string target);
}

/// <summary>
/// 以 <see cref="Process.Start(ProcessStartInfo)" /> 交給系統 shell 開啟目標。
/// </summary>
internal sealed class ShellProcessStarter : IShellProcessStarter {
    public void Start(string target) {
        // 回傳 null 代表 shell 交給既有處理序（例如已開啟的檔案總管），不代表失敗。
        using Process? process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    }
}
