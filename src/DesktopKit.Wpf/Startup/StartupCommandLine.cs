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
