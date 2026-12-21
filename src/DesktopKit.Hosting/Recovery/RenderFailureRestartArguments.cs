using System.Globalization;

namespace CloudyWing.DesktopKit.Hosting;

/// <summary>
/// 解析、剔除與組合繪圖執行緒失效換手時傳給新程序的命令列參數。
/// </summary>
/// <remarks>
/// 參數採 <c>--desktopkit-&lt;名稱&gt;=&lt;值&gt;</c> 形式，名稱帶套件前綴以避免與 App 自己的參數衝突，並由入口在啟動流程第一步剔除。
/// </remarks>
internal static class RenderFailureRestartArguments {
    internal const string RestartAfterPrefix = "--desktopkit-restart-after=";
    internal const string RestartTriggerPrefix = "--desktopkit-restart-trigger=";

    private const string ExceptionValue = "exception";
    private const string UnresponsiveValue = "unresponsive";

    /// <summary>
    /// 剔除所有以兩個保留前綴開頭的參數，並解析前一個程序識別碼與重啟來源。
    /// </summary>
    /// <remarks>
    /// 同一個前綴出現多次時以最後一個為準。識別碼以 <see cref="NumberStyles.None" /> 與不變文化特性解析，非正整數視為沒有識別碼；
    /// 來源值只認得 <c>exception</c> 與 <c>unresponsive</c>（區分大小寫），其他值視為沒有來源。
    /// </remarks>
    /// <param name="arguments">命令列參數。</param>
    /// <returns>剔除後的參數、前一個程序識別碼與重啟來源。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="arguments" /> 為 <see langword="null" />。</exception>
    internal static ParsedRestartArguments Parse(IReadOnlyList<string> arguments) {
        ArgumentNullException.ThrowIfNull(arguments);

        List<string> remaining = [];
        int? previousProcessId = null;
        RenderFailureTrigger? trigger = null;
        foreach (string argument in arguments) {
            if (argument.StartsWith(RestartAfterPrefix, StringComparison.Ordinal)) {
                previousProcessId = ParseProcessId(argument[RestartAfterPrefix.Length..]);
            } else if (argument.StartsWith(RestartTriggerPrefix, StringComparison.Ordinal)) {
                trigger = ParseTrigger(argument[RestartTriggerPrefix.Length..]);
            } else {
                remaining.Add(argument);
            }
        }

        return new ParsedRestartArguments(remaining, previousProcessId, trigger);
    }

    /// <summary>
    /// 組合新程序的命令列參數：原參數移除啟動最小化參數後，依序附加舊程序識別碼、重啟來源，需要時最後附加啟動最小化參數。
    /// </summary>
    /// <param name="originalArguments">目前程序已剔除重啟參數的命令列參數。</param>
    /// <param name="previousProcessId">目前（即將結束）程序的識別碼。</param>
    /// <param name="trigger">重啟來源。</param>
    /// <param name="startMinimized">若新程序要以最小化啟動，則為 <see langword="true" />；否則為 <see langword="false" />。</param>
    /// <param name="startMinimizedArgument">啟動最小化參數的名稱。</param>
    /// <returns>新程序的命令列參數。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="originalArguments" /> 或 <paramref name="startMinimizedArgument" /> 為 <see langword="null" />。</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="trigger" /> 不是已定義的值。</exception>
    internal static IReadOnlyList<string> Build(
        IReadOnlyList<string> originalArguments,
        int previousProcessId,
        RenderFailureTrigger trigger,
        bool startMinimized,
        string startMinimizedArgument
    ) {
        ArgumentNullException.ThrowIfNull(originalArguments);
        ArgumentNullException.ThrowIfNull(startMinimizedArgument);

        List<string> result = [.. originalArguments.Where(argument => !string.Equals(argument, startMinimizedArgument, StringComparison.Ordinal))];
        result.Add(RestartAfterPrefix + previousProcessId.ToString(CultureInfo.InvariantCulture));
        result.Add(RestartTriggerPrefix + FormatTrigger(trigger));
        if (startMinimized) {
            result.Add(startMinimizedArgument);
        }

        return result;
    }

    /// <summary>
    /// 目前程序由 dotnet 主機載入 App（<c>dotnet App.dll</c>）時，在新程序的參數最前面補上進入組件路徑；其他情況原樣回傳。
    /// </summary>
    /// <remarks>
    /// 由 dotnet 主機啟動時，<see cref="Environment.ProcessPath" /> 是 <c>dotnet.exe</c>，<see cref="System.Windows.StartupEventArgs.Args" /> 不含組件路徑，
    /// 新程序只用這些參數啟動會變成 <c>dotnet</c> 的子命令，無法載入 App。進入組件路徑取自 <see cref="System.Reflection.Assembly.Location" />，
    /// 在這個情境下是 App 的 <c>.dll</c> 檔案路徑。單一檔案發行時路徑為空字串，視為沒有路徑。
    /// </remarks>
    /// <param name="arguments">已剔除重啟參數的命令列參數。</param>
    /// <param name="processPath">目前程序的執行檔路徑。</param>
    /// <param name="entryAssemblyPath">App 進入組件的檔案路徑。</param>
    /// <returns>新程序使用的命令列參數。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="arguments" /> 為 <see langword="null" />。</exception>
    internal static IReadOnlyList<string> PrependEntryAssemblyForDotnetHost(
        IReadOnlyList<string> arguments,
        string? processPath,
        string? entryAssemblyPath
    ) {
        ArgumentNullException.ThrowIfNull(arguments);

        bool isDotnetHost = !string.IsNullOrEmpty(processPath)
            && string.Equals(System.IO.Path.GetFileName(processPath), "dotnet.exe", StringComparison.OrdinalIgnoreCase);
        if (!isDotnetHost || string.IsNullOrEmpty(entryAssemblyPath)) {
            return arguments;
        }

        return [entryAssemblyPath, .. arguments];
    }

    private static int? ParseProcessId(string value) {
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int processId) && processId > 0
            ? processId
            : null;
    }

    private static RenderFailureTrigger? ParseTrigger(string value) {
        return value switch {
            ExceptionValue => RenderFailureTrigger.Exception,
            UnresponsiveValue => RenderFailureTrigger.Unresponsive,
            _ => null
        };
    }

    private static string FormatTrigger(RenderFailureTrigger trigger) {
        return trigger switch {
            RenderFailureTrigger.Exception => ExceptionValue,
            RenderFailureTrigger.Unresponsive => UnresponsiveValue,
            _ => throw new ArgumentOutOfRangeException(nameof(trigger), trigger, "不是已定義的重啟來源。")
        };
    }
}
