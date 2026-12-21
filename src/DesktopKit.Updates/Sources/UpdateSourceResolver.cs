using System.Diagnostics.CodeAnalysis;

namespace CloudyWing.DesktopKit.Updates;

/// <summary>
/// 依 GitHub 儲存庫網址與選用的自訂 feed 決定更新來源。
/// </summary>
public static class UpdateSourceResolver {
    /// <summary>
    /// 解析更新來源。自訂 feed 為空白時使用 GitHub，有值但不合規時回傳失敗，不退回 GitHub。
    /// </summary>
    /// <param name="gitHubRepositoryUrl">GitHub 儲存庫網址。</param>
    /// <param name="customFeedUrl">選用的自訂 feed 網址。</param>
    /// <returns>解析結果。</returns>
    public static UpdateSourceResolution Resolve(string gitHubRepositoryUrl, string? customFeedUrl) {
        if (string.IsNullOrWhiteSpace(customFeedUrl)) {
            return TryParseHttpsUri(gitHubRepositoryUrl, out Uri? repository)
                ? UpdateSourceResolution.Success(new UpdateSourceSelection {
                    Kind = UpdateSourceKind.GitHub,
                    Location = repository
                })
                : UpdateSourceResolution.Failure(UpdateMessages.InvalidSource);
        }

        return TryParseHttpsUri(customFeedUrl, out Uri? feed)
            ? UpdateSourceResolution.Success(new UpdateSourceSelection {
                Kind = UpdateSourceKind.CustomFeed,
                Location = feed
            })
            : UpdateSourceResolution.Failure(UpdateMessages.InvalidSource);
    }

    private static bool TryParseHttpsUri(string? value, [NotNullWhen(true)] out Uri? uri) {
        uri = null;

        if (string.IsNullOrWhiteSpace(value)
            || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out Uri? parsed)
            || parsed.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrEmpty(parsed.Host)
            || !string.IsNullOrEmpty(parsed.UserInfo)) {
            return false;
        }

        uri = parsed;
        return true;
    }
}
