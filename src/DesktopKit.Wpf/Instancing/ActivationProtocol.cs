using System.Globalization;
using System.IO;
using System.Text;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 通知既有執行個體的文字協定。Client 送出一行啟用指令，server 回覆一行 <c>OK &lt;pid&gt;</c>。
/// </summary>
/// <remarks>
/// 指令版本 <c>/1</c> 不帶參數；版本 <c>/2</c> 在指令後附上旗標與逐一以 Base64 編碼的參數，旗標 <c>0</c> 表示未截斷，
/// <c>1</c> 表示送出前已截斷。沒有參數且未截斷時 client 仍送出 <c>/1</c>，使新的第二個執行個體可喚醒只認得 <c>/1</c> 的主要執行個體。
/// </remarks>
internal static class ActivationProtocol {
    internal const int MaxLineBytes = 256;
    internal const int MaxLineBytesV2 = 16384;

    internal static string FormatCommand(string appId) {
        return appId + ".Activate/1\n";
    }

    internal static string FormatCommand(string appId, ActivationRequest request) {
        if (request.Arguments.Count == 0 && !request.IsTruncated) {
            return FormatCommand(appId);
        }

        StringBuilder builder = new(appId);
        builder.Append(".Activate/2 ").Append(request.IsTruncated ? '1' : '0');
        foreach (string argument in request.Arguments) {
            builder.Append(' ').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(argument)));
        }

        return builder.Append('\n').ToString();
    }

    internal static bool IsActivateCommand(string appId, string? line) {
        return string.Equals(line, appId + ".Activate/1", StringComparison.Ordinal);
    }

    /// <summary>
    /// 解析 <c>/1</c> 或 <c>/2</c> 啟用指令，伺服端再套用一次上限，不信任用戶端。
    /// </summary>
    internal static bool TryParseCommand(string appId, string? line, out ActivationRequest request) {
        request = ActivationRequest.None;
        if (line is null) {
            return false;
        }

        if (IsActivateCommand(appId, line)) {
            return true;
        }

        string prefix = appId + ".Activate/2 ";
        if (!line.StartsWith(prefix, StringComparison.Ordinal)) {
            return false;
        }

        string[] tokens = line[prefix.Length..].Split(' ');
        if (tokens[0] is not ("0" or "1")) {
            return false;
        }

        bool isTruncated = tokens[0] == "1";
        List<string> arguments = new(tokens.Length - 1);
        for (int i = 1; i < tokens.Length; i++) {
            if (!TryDecodeToken(tokens[i], out string? argument)) {
                return false;
            }

            arguments.Add(argument);
        }

        if (arguments.Count > ActivationArguments.MaxArgumentCount) {
            arguments.RemoveRange(ActivationArguments.MaxArgumentCount, arguments.Count - ActivationArguments.MaxArgumentCount);
            isTruncated = true;
        }

        ActivationRequest limited = ActivationArguments.Limit(arguments);
        request = new ActivationRequest(limited.Arguments, isTruncated || limited.IsTruncated);
        return true;
    }

    internal static string FormatResponse(int processId) {
        return "OK " + processId.ToString(CultureInfo.InvariantCulture) + "\n";
    }

    internal static bool TryParseResponse(string? line, out int processId) {
        processId = 0;
        if (line is null || !line.StartsWith("OK ", StringComparison.Ordinal)) {
            return false;
        }

        return int.TryParse(line.AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out processId)
            && processId > 0;
    }

    /// <summary>
    /// 逐位元組讀取一行，不含換行字元。
    /// </summary>
    /// <returns>讀到的一行；串流結束或超過 <see cref="MaxLineBytes" /> 仍沒有換行時為 <see langword="null" />。</returns>
    internal static Task<string?> ReadLineAsync(Stream stream, CancellationToken cancellationToken) {
        return ReadLineAsync(stream, MaxLineBytes, cancellationToken);
    }

    /// <summary>
    /// 逐位元組讀取一行，不含換行字元，只消耗到換行為止，同一個串流可以連續讀取多行。
    /// </summary>
    /// <returns>讀到的一行；串流結束或超過 <paramref name="maxBytes" /> 仍沒有換行時為 <see langword="null" />。</returns>
    internal static async Task<string?> ReadLineAsync(Stream stream, int maxBytes, CancellationToken cancellationToken) {
        byte[] buffer = new byte[maxBytes];
        int count = 0;
        while (count < buffer.Length) {
            int read = await stream.ReadAsync(buffer.AsMemory(count, 1), cancellationToken).ConfigureAwait(false);
            if (read == 0) {
                return null;
            }

            if (buffer[count] == (byte)'\n') {
                return Encoding.UTF8.GetString(buffer, 0, count);
            }

            count++;
        }

        return null;
    }

    private static bool TryDecodeToken(string token, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? argument) {
        argument = null;
        foreach (char character in token) {
            // Convert.TryFromBase64String 會略過空白字元，這裡限定標準字母表，避免夾帶的空白被接受。
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('+' or '/' or '=')) {
                return false;
            }
        }

        byte[] buffer = new byte[token.Length];
        if (!Convert.TryFromBase64String(token, buffer, out int written)) {
            return false;
        }

        try {
            argument = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(buffer, 0, written);
            return true;
        } catch (DecoderFallbackException) {
            return false;
        }
    }
}
