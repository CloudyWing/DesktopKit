using System.IO;
using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 驗證要交給系統 shell 開啟的網址、檔案與資料夾，驗證的對象與實際啟動的對象相同。
/// </summary>
internal static class ExternalTargetValidator {
    private static readonly string[] DevicePathPrefixes = [@"\\?\", @"\\.\", @"\??\"];

    internal static UrlValidation ValidateUrl(string url, IReadOnlyCollection<string> allowedSchemes) {
        if (string.IsNullOrWhiteSpace(url)) {
            return new UrlValidation(ExternalTargetRejection.Blank, null);
        }

        if (ContainsControlCharacter(url) || !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)) {
            return new UrlValidation(ExternalTargetRejection.InvalidFormat, null);
        }

        if (!allowedSchemes.Contains(uri.Scheme, StringComparer.Ordinal)) {
            return new UrlValidation(ExternalTargetRejection.SchemeNotAllowed, null);
        }

        if (string.IsNullOrEmpty(uri.Host)) {
            return new UrlValidation(ExternalTargetRejection.MissingHost, null);
        }

        if (!string.IsNullOrEmpty(uri.UserInfo)) {
            return new UrlValidation(ExternalTargetRejection.HasUserInfo, null);
        }

        return new UrlValidation(ExternalTargetRejection.None, uri);
    }

    internal static FolderValidation ValidateFolder(string path, Func<string, bool> directoryExists) {
        ExternalTargetRejection rejection = NormalizePath(path, out string? fullPath);
        if (fullPath is null) {
            return new FolderValidation(ExternalLaunchStatus.Rejected, rejection, null);
        }

        // 必須先確認是存在的目錄才交給 shell：shell 對檔案路徑會執行該檔案。
        return directoryExists(fullPath)
            ? new FolderValidation(ExternalLaunchStatus.Started, ExternalTargetRejection.None, fullPath)
            : new FolderValidation(ExternalLaunchStatus.NotFound, ExternalTargetRejection.None, null);
    }

    /// <summary>
    /// 驗證並正規化檔案系統項目的路徑，拒絕裝置路徑與資料流語法。不檢查項目是否存在。
    /// </summary>
    /// <returns>拒絕原因；可接受時為 <see cref="ExternalTargetRejection.None" /> 且 <paramref name="fullPath" /> 有值。</returns>
    internal static ExternalTargetRejection NormalizeItemPath(string path, out string? fullPath) {
        ExternalTargetRejection rejection = NormalizePath(path, out fullPath);
        if (fullPath is null) {
            return rejection;
        }

        string normalizedPath = fullPath;
        if (DevicePathPrefixes.Any(prefix => normalizedPath.StartsWith(prefix, StringComparison.Ordinal))) {
            fullPath = null;
            return ExternalTargetRejection.DevicePath;
        }

        // 磁碟機代號之後的冒號是替代資料流語法，會讓實際開啟的對象與副檔名檢查的對象不同。
        if (fullPath.IndexOf(':', 2) >= 0) {
            fullPath = null;
            return ExternalTargetRejection.AlternateStream;
        }

        return ExternalTargetRejection.None;
    }

    private static ExternalTargetRejection NormalizePath(string path, out string? fullPath) {
        fullPath = null;
        if (string.IsNullOrWhiteSpace(path)) {
            return ExternalTargetRejection.Blank;
        }

        if (ContainsControlCharacter(path) || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0) {
            return ExternalTargetRejection.InvalidPath;
        }

        // 相對路徑依工作目錄解析，工作目錄可能被改變，結果不確定，因此一律拒絕。
        if (!Path.IsPathFullyQualified(path)) {
            return ExternalTargetRejection.NotFullyQualified;
        }

        try {
            fullPath = Path.GetFullPath(path);
        } catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException) {
            return ExternalTargetRejection.InvalidPath;
        }

        return ExternalTargetRejection.None;
    }

    private static bool ContainsControlCharacter(string value) {
        foreach (char character in value) {
            if (character < ' ' || character == '\u007F') {
                return true;
            }
        }

        return false;
    }
}
