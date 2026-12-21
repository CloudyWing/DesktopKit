namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 開機自動啟動的註冊，統一 Run 登錄機碼（非 MSIX）與 StartupTask（MSIX）兩種實作。
/// </summary>
public interface IStartupRegistration {
    /// <summary>
    /// 取得目前的註冊狀態。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>註冊狀態；無法判定時為 <see cref="StartupRegistrationState.Unknown" />。</returns>
    Task<StartupRegistrationState> GetStateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 啟用開機自動啟動。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>操作後的註冊狀態；寫入失敗（例如登錄寫入被拒絕、WinRT 呼叫失敗）或無法判定時為 <see cref="StartupRegistrationState.Unknown" />。</returns>
    /// <exception cref="InvalidOperationException">
    /// Run 登錄機碼實作無法組成命令列（例如執行檔路徑無效或命令列過長）時，以失敗的工作傳遞。
    /// </exception>
    Task<StartupRegistrationState> EnableAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// 停用開機自動啟動。
    /// </summary>
    /// <param name="cancellationToken">取消權杖。</param>
    /// <returns>操作後的註冊狀態；刪除失敗（例如登錄刪除被拒絕、WinRT 呼叫失敗）或無法判定時為 <see cref="StartupRegistrationState.Unknown" />。</returns>
    Task<StartupRegistrationState> DisableAsync(CancellationToken cancellationToken = default);
}
