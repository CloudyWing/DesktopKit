namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 判定重建前擷取到的路由是否可在重建後還原。
/// </summary>
internal static class WebViewRoute {
    /// <summary>
    /// 正規化以 <c>NavigationManager.ToBaseRelativePath</c> 取得的路由。
    /// </summary>
    /// <returns>可還原的路由；為 <see langword="null" />、空字串或含 <c>://</c>（絕對網址）時為 <see langword="null" />，表示沒有可還原的路由。</returns>
    internal static string? Normalize(string? route) {
        if (string.IsNullOrEmpty(route) || route.Contains("://", StringComparison.Ordinal)) {
            return null;
        }

        return route;
    }

    /// <summary>
    /// 驗證要導覽的 base 相對路由，只允許 App 自身的路由，避免把導覽變成開啟外部網址。
    /// </summary>
    /// <remarks>
    /// 驗證以去除前後空白後的值為準，並先把反斜線視為斜線，因為瀏覽器會把反斜線當成斜線解讀，
    /// 否則前導空白加 <c>//</c> 或反斜線、<c>/\</c>、<c>\/</c> 的路由會變成外部網址。
    /// </remarks>
    /// <param name="route">要導覽的路由，例如 <c>claude</c>、<c>/claude</c>、<c>claude?tab=1</c>。</param>
    /// <returns>去除前後空白後的路由。</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="route" /> 為 <see langword="null" /> 或空白、含 <c>://</c>、以 <c>//</c> 或反斜線開頭（含 <c>/\</c> 與 <c>\/</c>）、
    /// 含控制字元，在第一個 <c>/</c>、<c>?</c>、<c>#</c> 之前含冒號，或不是有效的相對路徑。
    /// </exception>
    internal static string NormalizeForNavigation(string? route) {
        if (string.IsNullOrWhiteSpace(route)) {
            throw new ArgumentException("路由不可為空白。", nameof(route));
        }

        string trimmed = route.Trim();
        string normalized = trimmed.Replace('\\', '/');
        if (normalized.Contains("://", StringComparison.Ordinal)
            || normalized.StartsWith("//", StringComparison.Ordinal)
            || trimmed[0] == '\\'
            || trimmed.Any(char.IsControl)
        ) {
            throw new ArgumentException("路由只能是 App 自身的相對路徑。", nameof(route));
        }

        // 第一段含冒號會被解讀為 scheme 或磁碟代號，例如 javascript:、mailto:、C:\。
        int firstSeparator = normalized.AsSpan().IndexOfAny('/', '?', '#');
        ReadOnlySpan<char> firstSegment = firstSeparator < 0 ? normalized : normalized.AsSpan(0, firstSeparator);
        if (firstSegment.Contains(':')
            || !Uri.TryCreate(normalized, UriKind.Relative, out _)
        ) {
            throw new ArgumentException("路由只能是 App 自身的相對路徑。", nameof(route));
        }

        return trimmed;
    }
}
