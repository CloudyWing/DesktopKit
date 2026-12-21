using System.IO;
using System.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 工作目錄位於安裝目錄內時，改到使用者目錄，避免行程鎖住安裝目錄而使更新或解除安裝失敗。
/// </summary>
/// <remarks>
/// <para>
/// 預設關閉（<see cref="WorkingDirectoryOptions.IsEnabled" /> 為 <see langword="false" />），必須由 App 在啟動時明確呼叫。
/// 呼叫順序：排在「把相對路徑的啟動參數轉成絕對路徑」之後，否則變更工作目錄會改變相對路徑的解析結果；
/// 也應排在建立單一執行個體協調者之前，使後續行程與管道都在新的工作目錄下運作。
/// </para>
/// <para>
/// 變更只影響之後以預設工作目錄啟動的子處理序與相對路徑解析，已開啟的檔案控制代碼不受影響。
/// </para>
/// </remarks>
public static partial class WorkingDirectoryGuard {
    /// <summary>
    /// 依選項修正工作目錄。判定或設定失敗時維持原工作目錄，不中斷啟動。
    /// </summary>
    /// <param name="options">選項。</param>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    /// <returns>已變更工作目錄時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options" /> 為 <see langword="null" />。</exception>
    public static bool Apply(WorkingDirectoryOptions options, ILogger? logger = null) {
        return Apply(
            options,
            logger,
            () => Environment.CurrentDirectory,
            directory => Environment.CurrentDirectory = directory,
            Directory.Exists
        );
    }

    internal static bool Apply(
        WorkingDirectoryOptions options,
        ILogger? logger,
        Func<string> getCurrent,
        Action<string> setCurrent,
        Func<string, bool> directoryExists
    ) {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.IsEnabled) {
            return false;
        }

        logger ??= NullLogger.Instance;
        try {
            string current = getCurrent();
            string application = options.ApplicationDirectory ?? AppContext.BaseDirectory;
            string? fallback = options.FallbackDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            string? replacement = ResolveReplacement(current, application, fallback, directoryExists);
            if (replacement is null) {
                return false;
            }

            setCurrent(replacement);
            LogChanged(logger, current, replacement);
            return true;
        } catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException or SecurityException
        ) {
            LogFailed(logger, exception);
            return false;
        }
    }

    // 目前工作目錄等於或位於應用程式目錄內才回傳替代目錄；替代目錄空白或不存在時回傳 null，不做任何變更。
    internal static string? ResolveReplacement(
        string current,
        string application,
        string? fallback,
        Func<string, bool> directoryExists
    ) {
        if (string.IsNullOrWhiteSpace(fallback) || !directoryExists(fallback)) {
            return null;
        }

        string currentFull = TrimEnd(Path.GetFullPath(current));
        string applicationFull = TrimEnd(Path.GetFullPath(application));

        // 子目錄判定附加分隔字元，避免 app2 被誤判為 app 的子目錄。
        bool isInside = string.Equals(currentFull, applicationFull, StringComparison.OrdinalIgnoreCase)
            || currentFull.StartsWith(applicationFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        return isInside ? fallback : null;
    }

    private static string TrimEnd(string path) {
        return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    [LoggerMessage(EventId = 4861, Level = LogLevel.Information, Message = "工作目錄已由 {OldDirectory} 變更為 {NewDirectory}。")]
    private static partial void LogChanged(ILogger logger, string oldDirectory, string newDirectory);

    [LoggerMessage(EventId = 4862, Level = LogLevel.Warning, Message = "無法判定或設定工作目錄，維持原工作目錄。")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
