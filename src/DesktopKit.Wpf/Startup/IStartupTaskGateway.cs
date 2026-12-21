using global::Windows.ApplicationModel;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 包裝 Windows 的 <see cref="StartupTask" />，讓狀態映射可以不依賴套件身分測試。
/// </summary>
internal interface IStartupTaskGateway {
    Task<StartupTaskState> GetStateAsync(string taskId);

    Task<StartupTaskState> RequestEnableAsync(string taskId);

    Task<StartupTaskState> DisableAsync(string taskId);
}

internal sealed class StartupTaskGateway : IStartupTaskGateway {
    public async Task<StartupTaskState> GetStateAsync(string taskId) {
        StartupTask task = await StartupTask.GetAsync(taskId);
        return task.State;
    }

    public async Task<StartupTaskState> RequestEnableAsync(string taskId) {
        StartupTask task = await StartupTask.GetAsync(taskId);
        return await task.RequestEnableAsync();
    }

    public async Task<StartupTaskState> DisableAsync(string taskId) {
        StartupTask task = await StartupTask.GetAsync(taskId);
        task.Disable();
        return task.State;
    }
}
