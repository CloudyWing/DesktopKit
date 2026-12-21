namespace CloudyWing.DesktopKit.Sample.Simulation;

/// <summary>
/// 保存示範用的發行版本模擬狀態，只存在記憶體，重新啟動後恢復為關閉。
/// </summary>
public sealed class SampleDistributionSimulation {
    private bool simulatePackaged;
    private bool simulateStartupDisabledByUser;

    /// <summary>
    /// 變更任一模擬開關時觸發。
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>
    /// 取得或設定一個值，用以指出是否模擬為 MSIX 版。
    /// </summary>
    public bool SimulatePackaged {
        get => simulatePackaged;
        set {
            if (simulatePackaged == value) {
                return;
            }

            simulatePackaged = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 取得或設定一個值，用以指出是否模擬開機自動啟動已被使用者在 Windows 設定停用。
    /// </summary>
    public bool SimulateStartupDisabledByUser {
        get => simulateStartupDisabledByUser;
        set {
            if (simulateStartupDisabledByUser == value) {
                return;
            }

            simulateStartupDisabledByUser = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
