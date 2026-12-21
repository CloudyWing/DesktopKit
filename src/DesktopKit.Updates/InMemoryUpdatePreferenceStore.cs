namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 只保存在記憶體的預設偏好儲存體，預設啟用自動檢查且尚未儲存下載方式，重新啟動後回到預設值。
/// </summary>
internal sealed class InMemoryUpdatePreferenceStore : IUpdatePreferenceStore {
    private volatile bool autoCheckEnabled = true;
    private volatile int downloadMode = -1;

    public bool LoadAutoCheckEnabled() {
        return autoCheckEnabled;
    }

    public Task SaveAutoCheckEnabledAsync(bool enabled, CancellationToken cancellationToken) {
        autoCheckEnabled = enabled;
        return Task.CompletedTask;
    }

    public UpdateDownloadMode? LoadDownloadMode() {
        int stored = downloadMode;
        return stored < 0 ? null : (UpdateDownloadMode)stored;
    }

    public Task SaveDownloadModeAsync(UpdateDownloadMode mode, CancellationToken cancellationToken) {
        downloadMode = (int)mode;
        return Task.CompletedTask;
    }
}
