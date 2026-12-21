using System.Globalization;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 單一執行個體使用的 Mutex 與 Named Pipe 名稱。
/// </summary>
/// <remarks>
/// Mutex 以 <c>Local\</c> 前綴本來就區分工作階段；Named Pipe 名稱是整台機器共用的命名空間，
/// 因此另外納入工作階段編號，同一使用者在兩個工作階段各自啟動時 Pipe 不會互相衝突。
/// </remarks>
/// <param name="MutexName">決定主要執行個體的 Mutex 名稱。</param>
/// <param name="PipeName">通知既有執行個體的 Named Pipe 名稱。</param>
internal sealed record SingleInstanceNames(string MutexName, string PipeName) {
    internal const string DefaultMutexFormat = "Local\\CloudyWing.DesktopKit.{AppId}-{Sid}";
    internal const string DefaultPipeFormat = "CloudyWing.DesktopKit.{AppId}-{Sid}-{SessionId}";

    private const int MaxMutexNameLength = 259;
    // Windows 限制完整路徑 \\.\pipe\<名稱> 為 256 個字元，前綴 \\.\pipe\ 佔 9 個字元，名稱本身最多 247 個字元。
    private const int MaxPipeNameLength = 247;

    private static readonly string[] Placeholders = ["{AppId}", "{Sid}", "{SessionId}"];

    internal static SingleInstanceNames Create(string appId, string sid, int sessionId) {
        return Create(appId, sid, sessionId, null, null);
    }

    internal static SingleInstanceNames Create(
        string appId,
        string sid,
        int sessionId,
        string? mutexFormat,
        string? pipeFormat
    ) {
        ValidateAppId(appId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sid);
        ValidateFormat(mutexFormat, nameof(mutexFormat));
        ValidateFormat(pipeFormat, nameof(pipeFormat));

        string sessionText = sessionId.ToString(CultureInfo.InvariantCulture);
        string mutexName = Expand(mutexFormat ?? DefaultMutexFormat, appId, sid, sessionText);
        string pipeName = Expand(pipeFormat ?? DefaultPipeFormat, appId, sid, sessionText);
        ValidateMutexName(mutexName);
        ValidatePipeName(pipeName);

        return new SingleInstanceNames(mutexName, pipeName);
    }

    internal static void ValidateAppId(string appId) {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);

        foreach (char character in appId) {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('.' or '-' or '_')) {
                throw new ArgumentException("AppId 只能包含英數字、點、連字號與底線。", nameof(appId));
            }
        }
    }

    private static void ValidateFormat(string? format, string paramName) {
        if (format is null) {
            return;
        }

        if (string.IsNullOrWhiteSpace(format)) {
            throw new ArgumentException("名稱格式不可為空白。", paramName);
        }

        // 逐字元切分：左大括號之後必須接完整的已知佔位符，其餘的大括號（未知、巢狀或未成對）一律不合法。
        int index = 0;
        while (index < format.Length) {
            char character = format[index];
            if (character == '}') {
                throw CreateInvalidFormatException(paramName);
            }

            if (character != '{') {
                index++;
                continue;
            }

            int start = index;
            string? matched = Array.Find(
                Placeholders,
                placeholder => string.CompareOrdinal(format, start, placeholder, 0, placeholder.Length) == 0
            );
            if (matched is null) {
                throw CreateInvalidFormatException(paramName);
            }

            index += matched.Length;
        }
    }

    private static ArgumentException CreateInvalidFormatException(string paramName) {
        return new ArgumentException(
            "名稱格式只能使用 {AppId}、{Sid} 與 {SessionId} 三個佔位符，且大括號必須成對。",
            paramName
        );
    }

    // 以序數取代，不使用 string.Format，避免大括號跳脫與格式例外。
    private static string Expand(string format, string appId, string sid, string sessionText) {
        return format
            .Replace("{AppId}", appId, StringComparison.Ordinal)
            .Replace("{Sid}", sid, StringComparison.Ordinal)
            .Replace("{SessionId}", sessionText, StringComparison.Ordinal);
    }

    private static void ValidateMutexName(string name) {
        ValidateNoControlCharacters(name, "Mutex 名稱");
        if (name.Length > MaxMutexNameLength) {
            throw new ArgumentException($"Mutex 名稱展開後長度不可超過 {MaxMutexNameLength} 個字元。");
        }

        if (!name.Contains('\\')) {
            return;
        }

        string? prefix = null;
        if (name.StartsWith("Local\\", StringComparison.Ordinal)) {
            prefix = "Local\\";
        } else if (name.StartsWith("Global\\", StringComparison.Ordinal)) {
            prefix = "Global\\";
        }

        if (prefix is null || name.Length == prefix.Length || name.IndexOf('\\', prefix.Length) >= 0) {
            throw new ArgumentException(
                "Mutex 名稱含反斜線時，只能以 Local\\ 或 Global\\ 開頭，前綴之後必須有名稱，且不可再有反斜線。"
            );
        }
    }

    private static void ValidatePipeName(string name) {
        ValidateNoControlCharacters(name, "Pipe 名稱");
        if (name.Length > MaxPipeNameLength) {
            throw new ArgumentException($"Pipe 名稱展開後長度不可超過 {MaxPipeNameLength} 個字元。");
        }

        if (name.Contains('\\') || name.Contains('/')) {
            throw new ArgumentException("Pipe 名稱不可包含反斜線或斜線。");
        }

        if (string.Equals(name, "anonymous", StringComparison.OrdinalIgnoreCase)) {
            throw new ArgumentException("Pipe 名稱不可為保留字 anonymous。");
        }
    }

    private static void ValidateNoControlCharacters(string name, string label) {
        foreach (char character in name) {
            if (character <= '\u001F') {
                throw new ArgumentException($"{label}不可包含控制字元。");
            }
        }
    }
}
