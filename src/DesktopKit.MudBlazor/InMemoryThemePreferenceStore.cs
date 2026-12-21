namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 只保存在記憶體的預設偏好儲存體，預設為 <see cref="ThemeMode.System" />，重新啟動後回到預設值。
/// </summary>
internal sealed class InMemoryThemePreferenceStore : IThemePreferenceStore {
    private volatile int mode = (int)ThemeMode.System;

    public ThemeMode Load() {
        return (ThemeMode)mode;
    }

    public Task SaveAsync(ThemeMode mode, CancellationToken cancellationToken) {
        this.mode = (int)mode;
        return Task.CompletedTask;
    }
}
