using MudBlazor;
using MudBlazor.Utilities;

namespace CloudyWing.DesktopKit.MudBlazor;

/// <summary>
/// 提供共用調色盤的 <see cref="MudTheme" /> 工廠。
/// </summary>
public static class DesktopKitTheme {
    /// <summary>
    /// 淺色模式的主色。
    /// </summary>
    public const string PrimaryLight = "#dc2626";

    /// <summary>
    /// 深色模式的主色。
    /// </summary>
    public const string PrimaryDark = "#fb923c";

    private static readonly string[] TraditionalChineseFontFamily = [
        "Roboto",
        "Microsoft JhengHei UI",
        "Microsoft JhengHei",
        "Helvetica",
        "Arial",
        "sans-serif"
    ];

    /// <summary>
    /// 建立共用主題。主色預設為 <see cref="PrimaryLight" /> 與 <see cref="PrimaryDark" />，可分別覆寫；
    /// Secondary 不由套件指定，未指定時保留 MudBlazor 預設值。兩種模式的色彩各自獨立，
    /// 色彩為 <see langword="null" /> 或空白表示不覆寫。
    /// </summary>
    /// <param name="options">主題選項；為 <see langword="null" /> 時使用全部預設值。</param>
    /// <returns>共用主題。</returns>
    /// <exception cref="ArgumentException">
    /// 任一色彩不是有效的色彩字串，<see cref="ArgumentException.ParamName" /> 為對應的 <see cref="DesktopKitThemeOptions" /> 屬性名稱。
    /// 接受十六進位（例如 <c>#1976d2</c>）、<c>rgb()</c> 與 <c>rgba()</c> 格式，不接受具名色（例如 <c>blue</c>）。
    /// </exception>
    public static MudTheme Create(DesktopKitThemeOptions? options = null) {
        MudColor? resolvedSecondaryLight = ResolveColor(options?.SecondaryLight, nameof(DesktopKitThemeOptions.SecondaryLight));
        MudColor? resolvedSecondaryDark = ResolveColor(options?.SecondaryDark, nameof(DesktopKitThemeOptions.SecondaryDark));
        MudColor? resolvedPrimaryLight = ResolveColor(options?.PrimaryLight, nameof(DesktopKitThemeOptions.PrimaryLight));
        MudColor? resolvedPrimaryDark = ResolveColor(options?.PrimaryDark, nameof(DesktopKitThemeOptions.PrimaryDark));

        PaletteLight light = new() {
            Background = "#ffffff",
            Surface = "#f6f6f7",
            DrawerBackground = "#f8f8f8",
            AppbarBackground = "#ffffff",
            AppbarText = "#1f2937",
            TextPrimary = "#1f2937",
            TextSecondary = "#4b5563",
            Divider = "rgba(176, 33, 33, .15)",
            LinesDefault = "#c2c2c4",
            LinesInputs = "#c2c2c4",
            Primary = resolvedPrimaryLight ?? new MudColor(PrimaryLight),
            PrimaryContrastText = "#ffffff",
            Tertiary = "#d97706"
        };
        PaletteDark dark = new() {
            Background = "#1c1b1f",
            Surface = "#161618",
            DrawerBackground = "#26242a",
            AppbarBackground = "#202127",
            AppbarText = "#f8fafc",
            TextPrimary = "#f8fafc",
            TextSecondary = "#a8a29e",
            Divider = "rgba(248, 250, 252, .12)",
            LinesDefault = "#3c3f44",
            LinesInputs = "#3c3f44",
            Primary = resolvedPrimaryDark ?? new MudColor(PrimaryDark),
            PrimaryContrastText = "#111827",
            Tertiary = "#d97706"
        };

        if (resolvedSecondaryLight is not null) {
            light.Secondary = resolvedSecondaryLight;
        }

        if (resolvedSecondaryDark is not null) {
            dark.Secondary = resolvedSecondaryDark;
        }

        MudTheme theme = new() {
            PaletteLight = light,
            PaletteDark = dark
        };

        if (options?.UseTraditionalChineseFonts == true) {
            ApplyTraditionalChineseFonts(theme);
        }

        return theme;
    }

    // MudBlazor 各字級預設只有西文字型，補上正體中文字型，避免部分中文字改用其他後備字型而粗細不一致。
    private static void ApplyTraditionalChineseFonts(MudTheme theme) {
        Typography typography = theme.Typography;
        BaseTypography[] levels = [
            typography.Default,
            typography.H1,
            typography.H2,
            typography.H3,
            typography.H4,
            typography.H5,
            typography.H6,
            typography.Subtitle1,
            typography.Subtitle2,
            typography.Body1,
            typography.Body2,
            typography.Button,
            typography.Caption,
            typography.Overline
        ];
        foreach (BaseTypography level in levels) {
            level.FontFamily = [.. TraditionalChineseFontFamily];
        }
    }

    private static MudColor? ResolveColor(string? value, string paramName) {
        if (string.IsNullOrWhiteSpace(value)) {
            return null;
        }

        try {
            return new MudColor(value.Trim());
        } catch (Exception ex) when (ex is ArgumentException or FormatException) {
            throw new ArgumentException($"'{value}' is not a valid color.", paramName, ex);
        }
    }
}
