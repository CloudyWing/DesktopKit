using System.IO;
using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 驗證要交給系統 shell 開啟的網址與資料夾，驗證的對象與實際啟動的對象相同。
/// </summary>
internal static class ExternalTargetValidator {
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
        if (string.IsNullOrWhiteSpace(path)) {
            return new FolderValidation(ExternalLaunchStatus.Rejected, ExternalTargetRejection.Blank, null);
        }

        if (ContainsControlCharacter(path) || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0) {
            return new FolderValidation(ExternalLaunchStatus.Rejected, ExternalTargetRejection.InvalidPath, null);
        }

        // 相對路徑依工作目錄解析，工作目錄可能被改變，結果不確定，因此一律拒絕。
        if (!Path.IsPathFullyQualified(path)) {
            return new FolderValidation(ExternalLaunchStatus.Rejected, ExternalTargetRejection.NotFullyQualified, null);
        }

        string fullPath;
        try {
            fullPath = Path.GetFullPath(path);
        } catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException) {
            return new FolderValidation(ExternalLaunchStatus.Rejected, ExternalTargetRejection.InvalidPath, null);
        }

        // 必須先確認是存在的目錄才交給 shell：shell 對檔案路徑會執行該檔案。
        return directoryExists(fullPath)
            ? new FolderValidation(ExternalLaunchStatus.Started, ExternalTargetRejection.None, fullPath)
            : new FolderValidation(ExternalLaunchStatus.NotFound, ExternalTargetRejection.None, null);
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
