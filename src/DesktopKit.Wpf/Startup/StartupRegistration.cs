using System.IO;
using System.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 在目前使用者的 <c>Run</c> 登錄機碼註冊、移除與查詢開機自動啟動。
/// </summary>
/// <remarks>
/// <para>
/// 機碼固定為 <c>HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run</c>，只影響目前使用者，不需要系統管理員權限。
/// 命令列為 <c>"&lt;完整路徑&gt;" 參數...</c>；<c>Run</c> 機碼的命令列不得超過 260 字元，超過時 <see cref="TryEnable" /> 擲出
/// <see cref="InvalidOperationException" />。以 dotnet 主機執行（執行檔為 dotnet.exe）時註冊會啟動錯誤的程式，同樣擲出，
/// 可由 <see cref="StartupRegistrationOptions.ExecutablePath" /> 指定正確的執行檔。
/// </para>
/// <para>
/// <see cref="StartupRegistrationState.Registered" /> 只代表 <c>Run</c> 機碼有該值。使用者在工作管理員停用啟動項目時，
/// Windows 另存停用狀態，值仍在 <c>Run</c> 機碼，本類別不讀取該狀態；Windows 也不保證 <c>Run</c> 項目的執行時間。
/// </para>
/// </remarks>
public sealed partial class StartupRegistration : IStartupRegistration {
    // Run 機碼的值是不超過 260 字元的命令列（官方文件：Run and RunOnce Registry Keys）。
    private const int MaxCommandLength = 260;

    private readonly IRunKeyStore store;
    private readonly string valueName;
    private readonly string[] arguments;
    private readonly string? executablePath;
    private readonly Func<string?> processPath;
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="StartupRegistration" /> 類別的新執行個體。
    /// </summary>
    /// <param name="options">選項。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentException">值名稱空白、含反斜線或控制字元，或參數含 <see langword="null" /> 或控制字元。</exception>
    public StartupRegistration(StartupRegistrationOptions options, ILogger<StartupRegistration>? logger = null)
        : this(options, new RegistryRunKeyStore(), () => Environment.ProcessPath, logger) {
    }

    internal StartupRegistration(
        StartupRegistrationOptions options,
        IRunKeyStore store,
        Func<string?> processPath,
        ILogger<StartupRegistration>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(processPath);

        if (string.IsNullOrWhiteSpace(options.ValueName)
            || options.ValueName.Contains('\\')
            || ContainsControlCharacter(options.ValueName)
        ) {
            throw new ArgumentException("登錄值名稱不可為空白，也不可含反斜線或控制字元。", nameof(options));
        }

        IReadOnlyList<string>? optionArguments = options.Arguments;
        if (optionArguments is null || optionArguments.Any(argument => argument is null || ContainsControlCharacter(argument))) {
            throw new ArgumentException("啟動參數不可含 null 或控制字元。", nameof(options));
        }

        this.store = store;
        this.processPath = processPath;
        valueName = options.ValueName;
        arguments = [.. optionArguments];
        executablePath = options.ExecutablePath;
        this.logger = logger ?? NullLogger<StartupRegistration>.Instance;
    }

    /// <summary>
    /// 取得目前的註冊狀態。讀取被拒絕等失敗時不擲例外，回傳 <see cref="StartupRegistrationState.Unknown" />。
    /// </summary>
    /// <returns>註冊狀態。</returns>
    public StartupRegistrationState GetState() {
        string? current;
        try {
            current = store.Read(valueName);
            if (current is null) {
                if (!store.Exists(valueName)) {
                    return StartupRegistrationState.NotRegistered;
                }

                // 值存在但不是字串（例如被其他工具改寫為 REG_DWORD），沒有例外可記錄。
                LogReadFailed(null);
                return StartupRegistrationState.Unknown;
            }
        } catch (Exception exception) when (IsRegistryFailure(exception)) {
            LogReadFailed(exception);
            return StartupRegistrationState.Unknown;
        }

        string expected;
        try {
            expected = BuildCommand();
        } catch (InvalidOperationException) {
            // 無法組成目前的命令列（例如找不到執行檔路徑），值必然與它不同。
            return StartupRegistrationState.RegisteredWithDifferentCommand;
        }

        return string.Equals(current, expected, StringComparison.OrdinalIgnoreCase)
            ? StartupRegistrationState.Registered
            : StartupRegistrationState.RegisteredWithDifferentCommand;
    }

    /// <summary>
    /// 寫入或覆寫開機啟動的登錄值。
    /// </summary>
    /// <returns>成功時為 <see langword="true" />；登錄寫入被拒絕（群組原則或防毒軟體）時為 <see langword="false" />。</returns>
    /// <exception cref="InvalidOperationException">
    /// 執行檔路徑為 <see langword="null" />、空白、不是完整路徑或是 dotnet.exe，或命令列超過 260 字元。
    /// </exception>
    public bool TryEnable() {
        string command = BuildCommand();

        try {
            store.Write(valueName, command);
        } catch (Exception exception) when (IsRegistryFailure(exception)) {
            LogWriteFailed(exception);
            return false;
        }

        LogRegistered();
        return true;
    }

    /// <summary>
    /// 刪除開機啟動的登錄值，值不存在也視為成功。
    /// </summary>
    /// <returns>成功時為 <see langword="true" />；登錄刪除被拒絕時為 <see langword="false" />。</returns>
    public bool TryDisable() {
        try {
            store.Delete(valueName);
        } catch (Exception exception) when (IsRegistryFailure(exception)) {
            LogWriteFailed(exception);
            return false;
        }

        LogRemoved();
        return true;
    }

    /// <summary>
    /// 只在 <c>Run</c> 值命令列的執行檔路徑與本執行個體的執行檔相同時刪除該值，供解除安裝時清除自己寫入的開機啟動。
    /// </summary>
    /// <remarks>
    /// 本執行個體的執行檔為 <see cref="StartupRegistrationOptions.ExecutablePath" />，未指定時為目前行程的執行檔。
    /// 只比對執行檔路徑（不分大小寫），不比對參數，因此帶或不帶啟動參數的值都視為本執行檔。
    /// 值不存在、值不是字串、執行檔路徑不同、無法取得本執行檔路徑，或本執行檔為 dotnet.exe（多個應用程式可能共用同一個 dotnet 主機，
    /// 無法辨識值屬於哪個應用程式）時，不刪除。
    /// </remarks>
    /// <returns>
    /// 登錄存取沒有失敗時為 <see langword="true" />，含已刪除、值不存在、值指向其他執行檔而保留；
    /// 讀取或刪除被拒絕時為 <see langword="false" />。
    /// </returns>
    public bool TryDisableIfMatchesExecutable() {
        string? current;
        try {
            current = store.Read(valueName);
        } catch (Exception exception) when (IsRegistryFailure(exception)) {
            LogReadFailed(exception);
            return false;
        }

        if (current is null) {
            // 值不存在，或存在但不是字串；兩者都不是本類別寫入的值，保留。
            return true;
        }

        if (!MatchesExecutable(current)) {
            LogKeptNotOwnedByExecutable();
            return true;
        }

        try {
            store.Delete(valueName);
        } catch (Exception exception) when (IsRegistryFailure(exception)) {
            LogWriteFailed(exception);
            return false;
        }

        LogRemoved();
        return true;
    }

    Task<StartupRegistrationState> IStartupRegistration.GetStateAsync(CancellationToken cancellationToken)
        => Task.FromResult(GetState());

    // 寫入被拒絕時回傳 Unknown，讓呼叫端與 StartupTask 版一樣以 Unknown 判定失敗；
    // 無法組成命令列時以失敗的 Task 傳遞 InvalidOperationException，不在呼叫當下同步擲出。
    Task<StartupRegistrationState> IStartupRegistration.EnableAsync(CancellationToken cancellationToken) {
        try {
            return Task.FromResult(TryEnable() ? GetState() : StartupRegistrationState.Unknown);
        } catch (InvalidOperationException exception) {
            return Task.FromException<StartupRegistrationState>(exception);
        }
    }

    Task<StartupRegistrationState> IStartupRegistration.DisableAsync(CancellationToken cancellationToken)
        => Task.FromResult(TryDisable() ? GetState() : StartupRegistrationState.Unknown);

    private static bool ContainsControlCharacter(string value) {
        return value.Any(character => character < ' ' || character == '\u007F');
    }

    private static bool IsRegistryFailure(Exception exception) {
        return exception is IOException or UnauthorizedAccessException or SecurityException;
    }

    private static bool IsDotnetHost(string path) {
        return string.Equals(Path.GetFileName(path), "dotnet.exe", StringComparison.OrdinalIgnoreCase);
    }

    private bool MatchesExecutable(string command) {
        if (!StartupCommandLine.TryGetExecutablePath(command, out string? actual) || !Path.IsPathFullyQualified(actual)) {
            return false;
        }

        string? expected = executablePath ?? processPath();
        if (string.IsNullOrWhiteSpace(expected) || !Path.IsPathFullyQualified(expected) || IsDotnetHost(expected)) {
            return false;
        }

        try {
            return string.Equals(Path.GetFullPath(actual), Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase);
        } catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException) {
            return false;
        }
    }

    private string BuildCommand() {
        string? path = executablePath ?? processPath();
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) {
            throw new InvalidOperationException("無法取得執行檔的完整路徑，請以 ExecutablePath 指定。");
        }

        if (IsDotnetHost(path)) {
            throw new InvalidOperationException("目前以 dotnet 主機執行，註冊會啟動錯誤的程式，請以 ExecutablePath 指定應用程式的執行檔。");
        }

        string command = StartupCommandLine.Build(path, arguments);
        if (command.Length > MaxCommandLength) {
            throw new InvalidOperationException($"開機啟動的命令列不得超過 {MaxCommandLength} 字元。");
        }

        return command;
    }

    [LoggerMessage(EventId = 4841, Level = LogLevel.Information, Message = "已註冊開機自動啟動。")]
    private partial void LogRegistered();

    [LoggerMessage(EventId = 4842, Level = LogLevel.Information, Message = "已移除開機自動啟動。")]
    private partial void LogRemoved();

    [LoggerMessage(EventId = 4843, Level = LogLevel.Warning, Message = "無法變更開機自動啟動的登錄值。")]
    private partial void LogWriteFailed(Exception exception);

    [LoggerMessage(EventId = 4844, Level = LogLevel.Warning, Message = "無法讀取開機自動啟動的登錄值。")]
    private partial void LogReadFailed(Exception? exception);

    [LoggerMessage(EventId = 4845, Level = LogLevel.Information, Message = "無法確認開機自動啟動的登錄值指向目前的執行檔，保留不刪除。")]
    private partial void LogKeptNotOwnedByExecutable();
}
