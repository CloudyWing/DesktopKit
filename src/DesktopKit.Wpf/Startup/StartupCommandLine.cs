using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 組成開機啟動的命令列。
/// </summary>
internal static class StartupCommandLine {
    /// <summary>
    /// 組成 <c>"&lt;完整路徑&gt;" 參數...</c>：路徑一律加雙引號；參數依 <c>CommandLineToArgvW</c> 的規則加引號與跳脫。
    /// </summary>
    internal static string Build(string path, IReadOnlyList<string> arguments) {
        StringBuilder builder = new();
        builder.Append('"').Append(path).Append('"');
        foreach (string argument in arguments) {
            builder.Append(' ');
            AppendArgument(builder, argument);
        }

        return builder.ToString();
    }

    /// <summary>
    /// 從 <c>Run</c> 值的命令列取出執行檔路徑：以雙引號開頭時取到下一個雙引號之前，否則取到第一個空白或 Tab 之前。
    /// 只取執行檔路徑，不解析參數。
    /// </summary>
    /// <returns>取得非空白的路徑時為 <see langword="true" />；找不到結尾引號或路徑為空時為 <see langword="false" />。</returns>
    internal static bool TryGetExecutablePath(string command, [NotNullWhen(true)] out string? path) {
        path = null;
        ReadOnlySpan<char> trimmed = command.AsSpan().TrimStart();
        if (trimmed.IsEmpty) {
            return false;
        }

        ReadOnlySpan<char> candidate;
        if (trimmed[0] == '"') {
            int end = trimmed[1..].IndexOf('"');
            if (end < 0) {
                return false;
            }

            candidate = trimmed.Slice(1, end);
        } else {
            int end = trimmed.IndexOfAny(' ', '\t');
            candidate = end < 0 ? trimmed : trimmed[..end];
        }

        if (candidate.IsEmpty) {
            return false;
        }

        path = candidate.ToString();
        return true;
    }

    private static void AppendArgument(StringBuilder builder, string argument) {
        if (argument.Length > 0 && argument.IndexOfAny([' ', '\t', '"']) < 0) {
            builder.Append(argument);
            return;
        }

        builder.Append('"');
        for (int index = 0; ; index++) {
            int backslashes = 0;
            while (index < argument.Length && argument[index] == '\\') {
                index++;
                backslashes++;
            }

            if (index == argument.Length) {
                // 結尾的連續反斜線緊接結尾引號，必須加倍。
                builder.Append('\\', backslashes * 2);
                break;
            }

            if (argument[index] == '"') {
                // 內嵌引號之前的反斜線加倍，再加一個反斜線跳脫引號。
                builder.Append('\\', (backslashes * 2) + 1).Append('"');
            } else {
                builder.Append('\\', backslashes).Append(argument[index]);
            }
        }

        builder.Append('"');
    }
}
