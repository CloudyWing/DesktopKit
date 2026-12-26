using System.ComponentModel;
using System.IO;
using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以系統 shell 開啟網址、資料夾與檔案的 <see cref="IExternalLauncher" /> 與 <see cref="IFileLauncher" /> 實作。
/// </summary>
/// <remarks>
/// <para>
/// 網址預設只允許 http 與 https，拒絕含帳號密碼者；啟動時使用驗證後的 <see cref="Uri.AbsoluteUri" />，不使用原始字串。
/// 資料夾必須是完整路徑且存在的目錄，不存在或指向檔案時回傳 <see cref="ExternalLaunchStatus.NotFound" />，不會交給 shell。
/// </para>
/// <para>
/// 檔案必須是完整路徑、副檔名在 <see cref="ExternalLauncherOptions.AllowedFileExtensions" /> 內且存在，才交給系統預設程式開啟，
/// 不附加任何引數。裝置路徑與替代資料流語法一律拒絕。在檔案總管中選取不套用副檔名清單。
/// </para>
/// <para>
/// 驗證與啟動都在執行緒集區執行，避免網路路徑或 shell 呼叫阻塞呼叫端。記錄只寫狀態與原因類別，不寫網址與路徑。
/// </para>
/// </remarks>
public sealed partial class ShellExternalLauncher : IExternalLauncher, IFileLauncher {
    // 這些類型交給 shell 開啟時會執行程式或腳本，因此不允許放進允許清單。
    private static readonly HashSet<string> ExecutableExtensions = new(StringComparer.OrdinalIgnoreCase) {
        ".exe", ".com", ".scr", ".pif", ".cpl", ".msi", ".msp", ".msix", ".msixbundle", ".appx", ".appxbundle",
        ".appinstaller", ".application", ".appref-ms", ".settingcontent-ms",
        ".bat", ".cmd", ".ps1", ".psm1", ".psd1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".jar",
        ".reg", ".lnk", ".url", ".scf", ".inf", ".dll", ".msc", ".chm"
    };

    private static readonly char[] InvalidExtensionCharacters = ['*', '?', ';', '|', '\\', '/', ':', '"', '<', '>'];

    private readonly IShellProcessStarter starter;
    private readonly Func<string, bool> directoryExists;
    private readonly string[] allowedSchemes;
    private readonly HashSet<string> allowedFileExtensions;
    private readonly Func<string, bool> fileExists;
    private readonly IFolderItemSelector selector;
    private readonly StaThreadRunner staRunner = new();
    private readonly ILogger logger;

    /// <summary>
    /// 初始化 <see cref="ShellExternalLauncher" /> 類別的新執行個體。
    /// </summary>
    /// <param name="options">選項；未傳入時使用預設值。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <exception cref="ArgumentException">
    /// <see cref="ExternalLauncherOptions.AllowedUrlSchemes" /> 為空、含空白，或含 http 與 https 以外的值；
    /// 或 <see cref="ExternalLauncherOptions.AllowedFileExtensions" /> 含格式不合或可執行類的副檔名。
    /// </exception>
    public ShellExternalLauncher(ExternalLauncherOptions? options = null, ILogger<ShellExternalLauncher>? logger = null)
        : this(new ShellProcessStarter(), Directory.Exists, options, logger) {
    }

    internal ShellExternalLauncher(
        IShellProcessStarter starter,
        Func<string, bool> directoryExists,
        ExternalLauncherOptions? options = null,
        ILogger<ShellExternalLauncher>? logger = null,
        Func<string, bool>? fileExists = null,
        IFolderItemSelector? selector = null
    ) {
        ArgumentNullException.ThrowIfNull(starter);
        ArgumentNullException.ThrowIfNull(directoryExists);

        this.starter = starter;
        this.directoryExists = directoryExists;
        ExternalLauncherOptions effective = options ?? new ExternalLauncherOptions();
        allowedSchemes = NormalizeSchemes(effective);
        allowedFileExtensions = NormalizeExtensions(effective);
        this.fileExists = fileExists ?? File.Exists;
        this.selector = selector ?? new ShellFolderItemSelector();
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

    /// <inheritdoc />
    public Task<ExternalLaunchStatus> OpenFileAsync(string path, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(path);

        return Task.Run(() => OpenFile(path), cancellationToken);
    }

    /// <inheritdoc />
    public Task<ExternalLaunchStatus> ShowInFolderAsync(string path, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(path);

        // Shell 的選取 API 使用 COM，需要在 STA 執行緒呼叫。
        return staRunner.RunAsync(() => ShowInFolder(path), cancellationToken);
    }

    private static HashSet<string> NormalizeExtensions(ExternalLauncherOptions options) {
        IReadOnlyCollection<string> extensions = options.AllowedFileExtensions
            ?? throw new ArgumentException("允許的副檔名清單不可為 null。", nameof(options));

        HashSet<string> result = new(StringComparer.OrdinalIgnoreCase);
        foreach (string? extension in extensions) {
            if (extension is null
                || extension.Length < 2
                || extension[0] != '.'
                || extension.IndexOfAny(InvalidExtensionCharacters) >= 0
                || extension.Any(character => char.IsWhiteSpace(character) || char.IsControl(character))
            ) {
                throw new ArgumentException("副檔名必須是 . 加一個以上的字元，且不可含萬用字元、分隔字元、空白或控制字元。", nameof(options));
            }

            if (ExecutableExtensions.Contains(extension)) {
                throw new ArgumentException($"可執行或腳本類的副檔名 {extension} 不可放進允許清單。", nameof(options));
            }

            result.Add(extension);
        }

        return result;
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

    private ExternalLaunchStatus OpenFile(string path) {
        ExternalTargetRejection rejection = ExternalTargetValidator.NormalizeItemPath(path, out string? fullPath);
        if (fullPath is null) {
            LogFileRejected(rejection);
            return ExternalLaunchStatus.Rejected;
        }

        // 副檔名先於存在檢查：不允許的類型不因檔案是否存在而得到不同結果。
        if (!allowedFileExtensions.Contains(Path.GetExtension(fullPath))) {
            LogFileRejected(ExternalTargetRejection.ExtensionNotAllowed);
            return ExternalLaunchStatus.Rejected;
        }

        // File.Exists 對資料夾回傳 false，資料夾不會經此交給 shell。
        return fileExists(fullPath) ? Start(fullPath) : ExternalLaunchStatus.NotFound;
    }

    private ExternalLaunchStatus ShowInFolder(string path) {
        ExternalTargetRejection rejection = ExternalTargetValidator.NormalizeItemPath(path, out string? fullPath);
        if (fullPath is null) {
            LogFileRejected(rejection);
            return ExternalLaunchStatus.Rejected;
        }

        if (!fileExists(fullPath) && !directoryExists(fullPath)) {
            return ExternalLaunchStatus.NotFound;
        }

        int result = selector.Select(fullPath);
        if (result < 0) {
            LogSelectFailed(result);
            return ExternalLaunchStatus.Failed;
        }

        return ExternalLaunchStatus.Started;
    }

    private ExternalLaunchStatus Start(string target) {
        try {
            starter.Start(target);
            return ExternalLaunchStatus.Started;
        } catch (Exception exception) when (
            exception is Win32Exception or InvalidOperationException or PlatformNotSupportedException or FileNotFoundException
        ) {
            // 例外訊息含啟動的檔名與工作目錄，只記錄類型與錯誤碼。
            LogStartFailed(exception.GetType().Name, (exception as Win32Exception)?.NativeErrorCode ?? exception.HResult);
            return ExternalLaunchStatus.Failed;
        }
    }

    [LoggerMessage(EventId = 4811, Level = LogLevel.Information, Message = "外部啟動的目標被拒絕，原因類別：{Reason}。")]
    private partial void LogRejected(ExternalTargetRejection reason);

    [LoggerMessage(EventId = 4812, Level = LogLevel.Information, Message = "要開啟的資料夾不存在。")]
    private partial void LogFolderNotFound();

    [LoggerMessage(EventId = 4813, Level = LogLevel.Warning, Message = "無法啟動外部目標，例外類型：{ExceptionType}，錯誤碼：{ErrorCode}。")]
    private partial void LogStartFailed(string exceptionType, int errorCode);

    [LoggerMessage(EventId = 4814, Level = LogLevel.Information, Message = "檔案啟動被拒絕，原因類別：{Reason}。")]
    private partial void LogFileRejected(ExternalTargetRejection reason);

    [LoggerMessage(EventId = 4815, Level = LogLevel.Warning, Message = "檔案總管選取項目失敗，HRESULT：{Result}。")]
    private partial void LogSelectFailed(int result);
}
