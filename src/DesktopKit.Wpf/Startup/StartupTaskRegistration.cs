using global::Windows.ApplicationModel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以 MSIX 的 StartupTask 註冊開機自動啟動。
/// </summary>
/// <remarks>
/// 只能在具有套件身分、且 manifest 宣告同名 StartupTask 的程序使用。使用者在 Windows 設定停用後，
/// App 無法以程式重新啟用，狀態為 <see cref="StartupRegistrationState.DisabledByUser" />，須由使用者到 Windows 設定重新開啟。
/// 任何 WinRT 例外都不會擲出，狀態回報 <see cref="StartupRegistrationState.Unknown" />。
/// </remarks>
public sealed partial class StartupTaskRegistration : IStartupRegistration {
    private readonly string taskId;
    private readonly IStartupTaskGateway gateway;
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="StartupTaskRegistration" /> 類別的新執行個體。
    /// </summary>
    /// <param name="taskId">manifest 宣告的 StartupTask 識別碼。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentException"><paramref name="taskId" /> 為 <see langword="null" /> 或空白。</exception>
    public StartupTaskRegistration(string taskId, ILogger<StartupTaskRegistration>? logger = null)
        : this(taskId, new StartupTaskGateway(), logger) {
    }

    internal StartupTaskRegistration(string taskId, IStartupTaskGateway gateway, ILogger<StartupTaskRegistration>? logger = null) {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        ArgumentNullException.ThrowIfNull(gateway);

        this.taskId = taskId;
        this.gateway = gateway;
        this.logger = logger ?? NullLogger<StartupTaskRegistration>.Instance;
    }

    /// <inheritdoc />
    public async Task<StartupRegistrationState> GetStateAsync(CancellationToken cancellationToken = default) {
        try {
            return Map(await gateway.GetStateAsync(taskId).ConfigureAwait(false));
        } catch (Exception exception) when (exception is not OperationCanceledException) {
            LogFailed(exception);
            return StartupRegistrationState.Unknown;
        }
    }

    /// <inheritdoc />
    public async Task<StartupRegistrationState> EnableAsync(CancellationToken cancellationToken = default) {
        try {
            StartupTaskState current = await gateway.GetStateAsync(taskId).ConfigureAwait(false);

            // 使用者或系統管理原則停用時，App 無法以程式重新啟用；已啟用時不需要再要求。
            return current == StartupTaskState.Disabled
                ? Map(await gateway.RequestEnableAsync(taskId).ConfigureAwait(false))
                : Map(current);
        } catch (Exception exception) when (exception is not OperationCanceledException) {
            LogFailed(exception);
            return StartupRegistrationState.Unknown;
        }
    }

    /// <inheritdoc />
    public async Task<StartupRegistrationState> DisableAsync(CancellationToken cancellationToken = default) {
        try {
            StartupTaskState current = await gateway.GetStateAsync(taskId).ConfigureAwait(false);

            return current == StartupTaskState.Enabled
                ? Map(await gateway.DisableAsync(taskId).ConfigureAwait(false))
                : Map(current);
        } catch (Exception exception) when (exception is not OperationCanceledException) {
            LogFailed(exception);
            return StartupRegistrationState.Unknown;
        }
    }

    private static StartupRegistrationState Map(StartupTaskState state) {
        return state switch {
            StartupTaskState.Disabled => StartupRegistrationState.NotRegistered,
            StartupTaskState.Enabled => StartupRegistrationState.Registered,
            StartupTaskState.DisabledByUser => StartupRegistrationState.DisabledByUser,
            StartupTaskState.DisabledByPolicy => StartupRegistrationState.DisabledByPolicy,
            StartupTaskState.EnabledByPolicy => StartupRegistrationState.EnabledByPolicy,
            _ => StartupRegistrationState.Unknown
        };
    }

    [LoggerMessage(EventId = 4853, Level = LogLevel.Warning, Message = "無法讀取或變更 StartupTask，可能是 manifest 未宣告該識別碼。")]
    private partial void LogFailed(Exception exception);
}
