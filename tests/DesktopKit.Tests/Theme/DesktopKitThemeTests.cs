using CloudyWing.DesktopKit.MudBlazor;
using MudBlazor;
using MudBlazor.Utilities;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Theme;

[TestFixture]
public sealed class DesktopKitThemeTests {
    [Test]
    public void Create_Default_UsesSharedPrimaryColors() {
        MudTheme theme = DesktopKitTheme.Create();

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#dc2626"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#fb923c"));
            Assert.That(DesktopKitTheme.PrimaryLight, Is.EqualTo("#dc2626"));
            Assert.That(DesktopKitTheme.PrimaryDark, Is.EqualTo("#fb923c"));
        }
    }

    [Test]
    public void Create_WithSecondary_AppliesEachModeSeparately() {
        MudTheme theme = DesktopKitTheme.Create(new DesktopKitThemeOptions {
            SecondaryLight = "#b02121",
            SecondaryDark = "#f97316"
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Secondary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#b02121"));
            Assert.That(theme.PaletteDark.Secondary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#f97316"));
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#dc2626"));
        }
    }

    [Test]
    public void Create_WithoutSecondary_KeepsMudBlazorDefaults() {
        MudTheme defaults = new();

        MudTheme theme = DesktopKitTheme.Create();

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Secondary, Is.EqualTo(defaults.PaletteLight.Secondary));
            Assert.That(theme.PaletteDark.Secondary, Is.EqualTo(defaults.PaletteDark.Secondary));
        }
    }

    [Test]
    public void Create_PrimaryOverrides_AppliesEachModeSeparately() {
        MudTheme theme = DesktopKitTheme.Create(new DesktopKitThemeOptions {
            PrimaryLight = "#2563eb",
            PrimaryDark = "#60a5fa"
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#2563eb"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#60a5fa"));
        }
    }

    [Test]
    public void Create_OnlyPrimaryLight_KeepsDefaultDarkPrimary() {
        MudTheme theme = DesktopKitTheme.Create(new DesktopKitThemeOptions { PrimaryLight = "#2563eb" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#2563eb"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#fb923c"));
        }
    }

    [Test]
    public void Create_OnlyPrimaryDark_KeepsDefaultLightPrimary() {
        MudTheme theme = DesktopKitTheme.Create(new DesktopKitThemeOptions { PrimaryDark = "#60a5fa" });

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#dc2626"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#60a5fa"));
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Create_BlankPrimary_UsesDefault(string blank) {
        MudTheme theme = DesktopKitTheme.Create(new DesktopKitThemeOptions {
            PrimaryLight = blank,
            PrimaryDark = blank
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#dc2626"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#fb923c"));
        }
    }

    [Test]
    public void Create_PrimaryOverride_KeepsContrastTextAndSecondary() {
        MudTheme baseline = DesktopKitTheme.Create(new DesktopKitThemeOptions {
            SecondaryLight = "#b02121",
            SecondaryDark = "#f97316"
        });

        MudTheme theme = DesktopKitTheme.Create(new DesktopKitThemeOptions {
            SecondaryLight = "#b02121",
            SecondaryDark = "#f97316",
            PrimaryLight = "#2563eb",
            PrimaryDark = "#60a5fa"
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.PrimaryContrastText.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#ffffff"));
            Assert.That(theme.PaletteDark.PrimaryContrastText.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#111827"));
            Assert.That(theme.PaletteLight.Secondary, Is.EqualTo(baseline.PaletteLight.Secondary));
            Assert.That(theme.PaletteDark.Secondary, Is.EqualTo(baseline.PaletteDark.Secondary));
        }
    }

    [Test]
    public void Create_NullOptions_EqualsDefaultOptions() {
        MudTheme withNull = DesktopKitTheme.Create(null);
        MudTheme withDefaults = DesktopKitTheme.Create(new DesktopKitThemeOptions());

        using (Assert.EnterMultipleScope()) {
            Assert.That(withNull.PaletteLight.Primary, Is.EqualTo(withDefaults.PaletteLight.Primary));
            Assert.That(withNull.PaletteDark.Primary, Is.EqualTo(withDefaults.PaletteDark.Primary));
            Assert.That(withNull.PaletteLight.Secondary, Is.EqualTo(withDefaults.PaletteLight.Secondary));
            Assert.That(withNull.PaletteDark.Secondary, Is.EqualTo(withDefaults.PaletteDark.Secondary));
            Assert.That(withNull.Typography.Body1.FontFamily, Is.EqualTo(withDefaults.Typography.Body1.FontFamily));
        }
    }

    [Test]
    public void Create_AllOptionsSet_AppliesEveryProperty() {
        DesktopKitThemeOptions options = new() {
            SecondaryLight = "#b02121",
            SecondaryDark = "#f97316",
            PrimaryLight = "#2563eb",
            PrimaryDark = "#60a5fa",
            UseTraditionalChineseFonts = true
        };

        MudTheme theme = DesktopKitTheme.Create(options);

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Secondary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#b02121"));
            Assert.That(theme.PaletteDark.Secondary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#f97316"));
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#2563eb"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#60a5fa"));
            Assert.That(theme.Typography.Body1.FontFamily, Does.Contain("Microsoft JhengHei UI"));
        }
    }

    [Test]
    public void Options_Defaults_MatchPreviousOptionalParameterDefaults() {
        DesktopKitThemeOptions options = new();

        using (Assert.EnterMultipleScope()) {
            Assert.That(options.SecondaryLight, Is.Null);
            Assert.That(options.SecondaryDark, Is.Null);
            Assert.That(options.PrimaryLight, Is.Null);
            Assert.That(options.PrimaryDark, Is.Null);
            Assert.That(options.UseTraditionalChineseFonts, Is.False);
        }
    }

    [Test]
    public void Create_InvalidPrimaryLight_ThrowsArgumentExceptionWithParamName() {
        ArgumentException? exception = Assert.Throws<ArgumentException>(() => DesktopKitTheme.Create(new DesktopKitThemeOptions { PrimaryLight = "not-a-color" }));

        Assert.That(exception!.ParamName, Is.EqualTo("PrimaryLight"));
    }

    [TestCase("#1976d2", "#1976d2")]
    [TestCase("rgb(25, 118, 210)", "#1976d2")]
    [TestCase("rgba(25, 118, 210, 1)", "#1976d2")]
    public void Create_DocumentedColorFormat_IsAccepted(string color, string expectedHex) {
        MudTheme theme = DesktopKitTheme.Create(new DesktopKitThemeOptions { PrimaryLight = color });

        Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo(expectedHex));
    }

    [Test]
    public void Create_NamedColor_ThrowsArgumentException() {
        ArgumentException? exception = Assert.Throws<ArgumentException>(() => DesktopKitTheme.Create(new DesktopKitThemeOptions { PrimaryLight = "blue" }));

        Assert.That(exception!.ParamName, Is.EqualTo("PrimaryLight"));
    }

    [TestCase("SecondaryLight")]
    [TestCase("SecondaryDark")]
    [TestCase("PrimaryDark")]
    public void Create_InvalidColor_ThrowsArgumentExceptionWithParamName(string paramName) {
        Action create = paramName switch {
            "SecondaryLight" => () => DesktopKitTheme.Create(new DesktopKitThemeOptions { SecondaryLight = "not-a-color" }),
            "SecondaryDark" => () => DesktopKitTheme.Create(new DesktopKitThemeOptions { SecondaryDark = "not-a-color" }),
            _ => () => DesktopKitTheme.Create(new DesktopKitThemeOptions { PrimaryDark = "not-a-color" })
        };

        ArgumentException? exception = Assert.Throws<ArgumentException>(() => create());

        Assert.That(exception!.ParamName, Is.EqualTo(paramName));
    }

    [Test]
    public void Create_UseTraditionalChineseFonts_AppliesFontFamilyToAllFourteenLevels() {
        string[] expected = ["Roboto", "Microsoft JhengHei UI", "Microsoft JhengHei", "Helvetica", "Arial", "sans-serif"];

        MudTheme theme = DesktopKitTheme.Create(new DesktopKitThemeOptions { UseTraditionalChineseFonts = true });

        IReadOnlyList<BaseTypography> levels = GetTypographyLevels(theme);
        using (Assert.EnterMultipleScope()) {
            Assert.That(levels, Has.Count.EqualTo(14));
            foreach (BaseTypography level in levels) {
                Assert.That(level.FontFamily, Is.EqualTo(expected));
            }
        }
    }

    [Test]
    public void Create_Default_KeepsMudBlazorFontsAndPalette() {
        MudTheme defaults = new();

        MudTheme theme = DesktopKitTheme.Create();

        using (Assert.EnterMultipleScope()) {
            foreach (BaseTypography level in GetTypographyLevels(theme)) {
                Assert.That(level.FontFamily ?? [], Has.None.Contain("Microsoft JhengHei"));
            }

            Assert.That(theme.Typography.Body1.FontFamily, Is.EqualTo(defaults.Typography.Body1.FontFamily));
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#dc2626"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#fb923c"));
        }
    }

    [Test]
    public void Create_UseTraditionalChineseFonts_DoesNotChangePalette() {
        MudTheme theme = DesktopKitTheme.Create(new DesktopKitThemeOptions {
            SecondaryLight = "#b02121",
            SecondaryDark = "#f97316",
            UseTraditionalChineseFonts = true
        });

        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Secondary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#b02121"));
            Assert.That(theme.PaletteDark.Secondary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#f97316"));
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#dc2626"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#fb923c"));
        }
    }

    [Test]
    public void Create_CalledTwiceWithFonts_DoesNotShareFontArrays() {
        MudTheme first = DesktopKitTheme.Create(new DesktopKitThemeOptions { UseTraditionalChineseFonts = true });
        MudTheme second = DesktopKitTheme.Create(new DesktopKitThemeOptions { UseTraditionalChineseFonts = true });

        Assert.That(first.Typography.Body1.FontFamily, Is.Not.SameAs(second.Typography.Body1.FontFamily));
    }

    private static IReadOnlyList<BaseTypography> GetTypographyLevels(MudTheme theme) {
        Typography typography = theme.Typography;
        return [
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
    }
}
