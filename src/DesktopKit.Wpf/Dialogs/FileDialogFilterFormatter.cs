using CloudyWing.DesktopKit.Core;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 開啟檔案對話框的請求，欄位為已轉換與驗證的值。
/// </summary>
internal sealed record OpenFileDialogRequest(string? Title, string? Filter, string? InitialDirectory, string? SuggestedFileName);

/// <summary>
/// 選取資料夾對話框的請求。
/// </summary>
internal sealed record FolderDialogRequest(string? Title, string? InitialDirectory);

/// <summary>
/// 另存新檔對話框的請求，<paramref name="DefaultExtension" /> 不含前置點。
/// </summary>
internal sealed record SaveFileDialogRequest(
    string? Title,
    string? Filter,
    string? InitialDirectory,
    string? SuggestedFileName,
    string? DefaultExtension,
    bool IsOverwritePromptEnabled
);

/// <summary>
/// 把 <see cref="FileTypeFilter" /> 轉為 WPF 檔案對話框的篩選字串，並驗證篩選與預設副檔名。
/// </summary>
internal static class FileDialogFilterFormatter {
    private static readonly char[] InvalidExtensionCharacters = ['*', '?', ';', '|', '\\', '/', ':', '"', '<', '>'];

    /// <summary>
    /// 轉換篩選清單；<see langword="null" /> 或空清單回傳 <see langword="null" />（不篩選）。
    /// </summary>
    /// <exception cref="ArgumentException">說明空白、含 <c>|</c> 或控制字元，或副檔名不合法。</exception>
    internal static string? Format(IReadOnlyList<FileTypeFilter>? filters) {
        if (filters is null || filters.Count == 0) {
            return null;
        }

        List<string> parts = [];
        foreach (FileTypeFilter filter in filters) {
            ArgumentNullException.ThrowIfNull(filter);
            ValidateDescription(filter.Description);

            IReadOnlyList<string> extensions = filter.Extensions ?? [];
            foreach (string extension in extensions) {
                ValidateExtension(extension);
            }

            string patterns = extensions.Count == 0
                ? "*.*"
                : string.Join(';', extensions.Select(extension => "*" + extension));
            parts.Add(filter.Description + "|" + patterns);
        }

        return string.Join('|', parts);
    }

    /// <summary>
    /// 驗證預設副檔名並去掉前置點；<see langword="null" /> 回傳 <see langword="null" />。
    /// </summary>
    /// <exception cref="ArgumentException">副檔名不合法。</exception>
    internal static string? NormalizeDefaultExtension(string? extension) {
        if (extension is null) {
            return null;
        }

        ValidateExtension(extension);
        return StripLeadingDot(extension);
    }

    internal static string StripLeadingDot(string extension) {
        return extension.StartsWith('.') ? extension[1..] : extension;
    }

    private static void ValidateDescription(string description) {
        if (string.IsNullOrWhiteSpace(description)
            || description.Contains('|')
            || description.Any(char.IsControl)
        ) {
            throw new ArgumentException("檔案類型說明不可為空白，也不可含 | 或控制字元。");
        }
    }

    private static void ValidateExtension(string? extension) {
        if (extension is null
            || extension.Length < 2
            || extension[0] != '.'
            || extension.IndexOfAny(InvalidExtensionCharacters) >= 0
            || extension.Any(character => char.IsWhiteSpace(character) || char.IsControl(character))
        ) {
            throw new ArgumentException("副檔名必須是 . 加一個以上的字元，且不可含萬用字元、分隔字元、空白或控制字元。");
        }
    }
}
