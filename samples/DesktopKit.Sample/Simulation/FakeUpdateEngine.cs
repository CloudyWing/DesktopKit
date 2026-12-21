using System.IO;
using CloudyWing.DesktopKit.Updates;

namespace CloudyWing.DesktopKit.Sample.Simulation;

/// <summary>
/// 下次檢查更新時模擬的結果。
/// </summary>
public enum CheckScenario {
    /// <summary>
    /// 沒有新版本。
    /// </summary>
    NoUpdate,

    /// <summary>
    /// 有新版本 1.2.3。
    /// </summary>
    UpdateAvailable,

    /// <summary>
    /// 檢查失敗。
    /// </summary>
    CheckFails
}

/// <summary>
/// 模擬的更新引擎，不連線也不結束處理序，供示範更新流程的每個狀態。
/// </summary>
public sealed class FakeUpdateEngine : IUpdateEngine {
    private const string SampleReleaseNotes = "- 修正匯出資料時偶爾中斷的問題\n- 新增更新模式設定\n- 改善啟動速度";

    private volatile bool isInstalled;
    private volatile bool hasPendingUpdate;

    /// <summary>
    /// 在模擬設定或模擬呼叫紀錄改變時觸發。
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// 取得或設定是否模擬為安裝版。
    /// </summary>
    public bool IsInstalled {
        get => isInstalled;
        set {
            isInstalled = value;
            Changed?.Invoke();
        }
    }

    /// <inheritdoc />
    public string CurrentVersion => "1.0.0";

    /// <inheritdoc />
    public bool HasPendingUpdate => hasPendingUpdate;

    /// <summary>
    /// 取得或設定下次檢查更新的結果。
    /// </summary>
    public CheckScenario Scenario { get; set; } = CheckScenario.UpdateAvailable;

    /// <summary>
    /// 取得或設定下載是否在中途失敗。
    /// </summary>
    public bool DownloadFails { get; set; }

    /// <summary>
    /// 取得最近一次套用呼叫的說明，尚未呼叫時為 <see langword="null" />。
    /// </summary>
    public string? LastApplyMessage { get; private set; }

    /// <inheritdoc />
    public async Task<UpdateOffer?> CheckAsync(UpdateSourceSelection source, CancellationToken cancellationToken) {
        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);

        return Scenario switch {
            CheckScenario.CheckFails => throw new InvalidOperationException("模擬的檢查失敗。"),
            CheckScenario.UpdateAvailable => new UpdateOffer { Version = "1.2.3", ReleaseNotes = SampleReleaseNotes },
            _ => null
        };
    }

    /// <inheritdoc />
    public async Task DownloadAsync(UpdateOffer offer, IProgress<int> progress, CancellationToken cancellationToken) {
        for (int percent = 0; percent <= 100; percent += 10) {
            progress.Report(percent);

            if (DownloadFails && percent >= 50) {
                throw new IOException("模擬的下載失敗。");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(300), cancellationToken);
        }

        hasPendingUpdate = true;
    }

    /// <inheritdoc />
    public void ApplyAndRestart(UpdateOffer offer) {
        LastApplyMessage = $"已呼叫套用（模擬），版本 {offer.Version}";
        Changed?.Invoke();
    }

    /// <inheritdoc />
    public void ApplyOnExit(UpdateOffer? offer) {
        LastApplyMessage = "已呼叫關閉時套用（模擬）";
        Changed?.Invoke();
    }
}
