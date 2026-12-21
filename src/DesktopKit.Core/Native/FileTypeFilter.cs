namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 檔案對話框的檔案類型篩選。
/// </summary>
public sealed record FileTypeFilter {
    /// <summary>
    /// 取得顯示給使用者的說明文字，例如「JSON 檔案」。
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// 取得含前置點的副檔名，例如 <c>.json</c>；空清單代表所有檔案。
    /// </summary>
    /// <exception cref="ArgumentNullException">設定為 <see langword="null" />。</exception>
    public required IReadOnlyList<string> Extensions {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// 比較兩個篩選是否相等：說明文字相同，且副檔名清單的內容依序相同（不比較清單的參考）。
    /// </summary>
    /// <param name="other">要比較的篩選。</param>
    /// <returns>若相等則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    public bool Equals(FileTypeFilter? other) {
        return other is not null
            && string.Equals(Description, other.Description, StringComparison.Ordinal)
            && Extensions.SequenceEqual(other.Extensions, StringComparer.Ordinal);
    }

    /// <summary>
    /// 取得與 <see cref="Equals(FileTypeFilter?)" /> 一致的雜湊碼。
    /// </summary>
    /// <returns>雜湊碼。</returns>
    public override int GetHashCode() {
        HashCode hash = new();
        hash.Add(Description, StringComparer.Ordinal);
        foreach (string extension in Extensions) {
            hash.Add(extension, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
}
