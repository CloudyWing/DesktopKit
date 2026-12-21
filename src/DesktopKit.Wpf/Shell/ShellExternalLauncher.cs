using System.ComponentModel;
using System.IO;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以系統 shell 開啟網址與資料夾的 <see cref="IExternalLauncher" /> 實作。
/// </summary>
/// <remarks>
/// <para>
/// 網址預設只允許 http 與 https，拒絕含帳號密碼者；啟動時使用驗證後的 <see cref="Uri.AbsoluteUri" />，不使用原始字串。
/// 資料夾必須是完整路徑且存在的目錄，不存在或指向檔案時回傳 <see cref="ExternalLaunchStatus.NotFound" />，不會交給 shell。
/// </para>
/// <para>
/// 驗證與啟動都在執行緒集區執行，避免網路路徑或 shell 呼叫阻塞呼叫端。記錄只寫狀態與原因類別，不寫網址與路徑。
/// </para>
/// </remarks>
public sealed partial class ShellExternalLauncher : IExternalLauncher {
    private readonly IShellProcessStarter starter;
    private readonly Func<string, bool> directoryExists;
    private readonly string[] allowedSchemes;
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="ShellExternalLauncher" /> 類別的新執行個體。
    /// </summary>
    /// <param name="options">選項；未傳入時使用預設值。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentException"><see cref="ExternalLauncherOptions.AllowedUrlSchemes" /> 為空、含空白，或含 http 與 https 以外的值。</exception>
    public ShellExternalLauncher(ExternalLauncherOptions? options = null, ILogger<ShellExternalLauncher>? logger = null)
        : this(new ShellProcessStarter(), Directory.Exists, options, logger) {
    }

    internal ShellExternalLauncher(
        IShellProcessStarter starter,
        Func<string, bool> directoryExists,
        ExternalLauncherOptions? options = null,
        ILogger<ShellExternalLauncher>? logger = null
    ) {
        ArgumentNullException.ThrowIfNull(starter);
        ArgumentNullException.ThrowIfNull(directoryExists);

        this.starter = starter;
        this.directoryExists = directoryExists;
        allowedSchemes = NormalizeSchemes(options ?? new ExternalLauncherOptions());
        this.logger = logger ?? NullLogger<ShellExternalLauncher>.Instance;
    }

    /// <inheritdoc />
    public Task<ExternalLaunchStatus> OpenUrlAsync(string url, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(url);

        return Task.Run(() => OpenUrl(url), cancellationToken);
    }

    /// <inheritdoc />
    public Task<ExternalLaunchStatus> OpenFolderAsync(string path, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(path);

        return Task.Run(() => OpenFolder(path), cancellationToken);
    }

    private static string[] NormalizeSchemes(ExternalLauncherOptions options) {
        IReadOnlyCollection<string>? schemes = options.AllowedUrlSchemes;
        if (schemes is null || schemes.Count == 0) {
            throw new ArgumentException("允許的網址協定不可為空。", nameof(options));
        }

        List<string> normalized = [];
        foreach (string? scheme in schemes) {
            string? lower = scheme?.ToLowerInvariant();
            if (lower is not ("http" or "https")) {
                throw new ArgumentException("允許的網址協定只能是 http 與 https。", nameof(options));
            }

            if (!normalized.Contains(lower)) {
                normalized.Add(lower);
            }
        }

        return [.. normalized];
    }

    private ExternalLaunchStatus OpenUrl(string url) {
        UrlValidation validation = ExternalTargetValidator.ValidateUrl(url, allowedSchemes);
        if (!validation.IsValid || validation.Uri is null) {
            LogRejected(validation.Rejection);
            return ExternalLaunchStatus.Rejected;
        }

        return Start(validation.Uri.AbsoluteUri);
    }

    private ExternalLaunchStatus OpenFolder(string path) {
        FolderValidation validation = ExternalTargetValidator.ValidateFolder(path, directoryExists);
        if (validation.Status == ExternalLaunchStatus.Rejected) {
            LogRejected(validation.Rejection);
            return ExternalLaunchStatus.Rejected;
        }

        if (!validation.IsValid || validation.FullPath is null) {
            LogFolderNotFound();
            return ExternalLaunchStatus.NotFound;
        }

        return Start(validation.FullPath);
    }

    private ExternalLaunchStatus Start(string target) {
        try {
            starter.Start(target);
            return ExternalLaunchStatus.Started;
        } catch (Exception exception) when (
            exception is Win32Exception or InvalidOperationException or PlatformNotSupportedException or FileNotFoundException
        ) {
            LogStartFailed(exception);
            return ExternalLaunchStatus.Failed;
        }
    }

    [LoggerMessage(EventId = 4811, Level = LogLevel.Information, Message = "外部啟動的目標被拒絕，原因類別：{Reason}。")]
    private partial void LogRejected(ExternalTargetRejection reason);

    [LoggerMessage(EventId = 4812, Level = LogLevel.Information, Message = "要開啟的資料夾不存在。")]
    private partial void LogFolderNotFound();

    [LoggerMessage(EventId = 4813, Level = LogLevel.Warning, Message = "無法啟動外部目標。")]
    private partial void LogStartFailed(Exception exception);
}
