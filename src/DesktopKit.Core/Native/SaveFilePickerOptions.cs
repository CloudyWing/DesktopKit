namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// 另存新檔對話框的選項。
/// </summary>
public sealed record SaveFilePickerOptions {
    private IReadOnlyList<FileTypeFilter> filters = [];

    /// <summary>
    /// 取得對話框標題；未設定時使用系統預設。
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// 取得檔案類型篩選；空清單代表不篩選。
    /// </summary>
    /// <exception cref="ArgumentNullException">設定為 <see langword="null" />。</exception>
    public IReadOnlyList<FileTypeFilter> Filters {
        get => filters;
        init => filters = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// 取得初始資料夾；不存在時由實作忽略。
    /// </summary>
    public string? InitialDirectory { get; init; }

    /// <summary>
    /// 取得建議的檔名；未設定時使用系統預設。
    /// </summary>
    public string? SuggestedFileName { get; init; }

    /// <summary>
    /// 取得預設副檔名（含前置點，例如 <c>.json</c>），使用者未輸入副檔名時附加。
    /// </summary>
    public string? DefaultExtension { get; init; }

    /// <summary>
    /// 取得一個值，用以指出選到已存在的檔案時，系統對話框是否詢問要取代。預設為 <see langword="true" />。
    /// </summary>
    /// <remarks>
    /// 設為 <see langword="false" /> 時，回傳的路徑可能指向既有檔案，由呼叫端處理檔案已存在的情況。
    /// </remarks>
    public bool IsOverwritePromptEnabled { get; init; } = true;

    /// <summary>
    /// 比較兩個選項是否相等：各屬性相同，且篩選清單的內容依序相同（不比較清單的參考）。
    /// </summary>
    /// <param name="other">要比較的選項。</param>
    /// <returns>若相等則為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    public bool Equals(SaveFilePickerOptions? other) {
        return other is not null
            && string.Equals(Title, other.Title, StringComparison.Ordinal)
            && Filters.SequenceEqual(other.Filters)
            && string.Equals(InitialDirectory, other.InitialDirectory, StringComparison.Ordinal)
            && string.Equals(SuggestedFileName, other.SuggestedFileName, StringComparison.Ordinal)
            && string.Equals(DefaultExtension, other.DefaultExtension, StringComparison.Ordinal)
            && IsOverwritePromptEnabled == other.IsOverwritePromptEnabled;
    }

    /// <summary>
    /// 取得與 <see cref="Equals(SaveFilePickerOptions?)" /> 一致的雜湊碼。
    /// </summary>
    /// <returns>雜湊碼。</returns>
    public override int GetHashCode() {
        HashCode hash = new();
        hash.Add(Title, StringComparer.Ordinal);
        foreach (FileTypeFilter filter in Filters) {
            hash.Add(filter);
        }

        hash.Add(InitialDirectory, StringComparer.Ordinal);
        hash.Add(SuggestedFileName, StringComparer.Ordinal);
        hash.Add(DefaultExtension, StringComparer.Ordinal);
        hash.Add(IsOverwritePromptEnabled);
        return hash.ToHashCode();
    }
}
