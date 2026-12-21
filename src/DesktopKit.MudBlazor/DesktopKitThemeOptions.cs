namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 建立共用主題時的選項。日後新增選項以屬性加入，不改變 <see cref="DesktopKitTheme.Create(DesktopKitThemeOptions?)" /> 的簽章。
/// </summary>
/// <remarks>
/// 兩種模式的色彩各自獨立，色彩屬性為 <see langword="null" /> 或空白表示不覆寫。
/// 可用的色彩格式為十六進位（例如 <c>#1976d2</c>）、<c>rgb()</c> 與 <c>rgba()</c>，不接受具名色（例如 <c>blue</c>），
/// 色彩無效時 <see cref="DesktopKitTheme.Create(DesktopKitThemeOptions?)" /> 擲出 <see cref="ArgumentException" />。
/// </remarks>
public sealed record DesktopKitThemeOptions {
    /// <summary>
    /// 取得淺色模式的 Secondary 色彩。
    /// </summary>
    /// <value>預設為 <see langword="null" />，保留 MudBlazor 預設值。</value>
    public string? SecondaryLight { get; init; }

    /// <summary>
    /// 取得深色模式的 Secondary 色彩。
    /// </summary>
    /// <value>預設為 <see langword="null" />，保留 MudBlazor 預設值。</value>
    public string? SecondaryDark { get; init; }

    /// <summary>
    /// 取得淺色模式的主色。
    /// </summary>
    /// <value>預設為 <see langword="null" />，使用 <see cref="DesktopKitTheme.PrimaryLight" />。</value>
    public string? PrimaryLight { get; init; }

    /// <summary>
    /// 取得深色模式的主色。
    /// </summary>
    /// <value>預設為 <see langword="null" />，使用 <see cref="DesktopKitTheme.PrimaryDark" />。</value>
    public string? PrimaryDark { get; init; }

    /// <summary>
    /// 取得一個值，用以指出是否在所有字級的字型家族加入 Roboto 與微軟正黑體 UI。
    /// 套件不載入字型檔，Roboto 只在系統已安裝時生效。
    /// </summary>
    /// <value>預設為 <see langword="false" />，字型維持 MudBlazor 預設值。</value>
    public bool UseTraditionalChineseFonts { get; init; }
}
