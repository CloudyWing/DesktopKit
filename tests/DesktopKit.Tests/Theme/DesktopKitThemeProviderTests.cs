using Bunit;
using CloudyWing.DesktopKit.MudBlazor;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Utilities;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Theme;

[TestFixture]
public sealed class DesktopKitThemeProviderTests : ComponentTestFixture {
    [TestCase(ThemeMode.Light, "dk-theme-light")]
    [TestCase(ThemeMode.Dark, "dk-theme-dark")]
    public void Render_FixedMode_UsesMatchingWrapperClass(ThemeMode mode, string expectedClass) {
        RegisterThemeService(mode);

        IRenderedComponent<DesktopKitThemeProvider> cut = RenderProvider();

        Assert.That(cut.FindAll("." + expectedClass), Has.Count.EqualTo(1));
        Assert.That(cut.Find("." + expectedClass).TextContent, Does.Contain("內容"));
    }

    [TestCase(true, "dk-theme-dark")]
    [TestCase(false, "dk-theme-light")]
    public void Render_SystemMode_FollowsSystemColorScheme(bool systemIsDark, string expectedClass) {
        Context.JSInterop.Setup<bool>("mudThemeProvider.isDarkMode").SetResult(systemIsDark);
        RegisterThemeService(ThemeMode.System);

        IRenderedComponent<DesktopKitThemeProvider> cut = RenderProvider();

        cut.WaitForState(() => cut.FindAll("." + expectedClass).Count == 1);
        Assert.That(cut.FindAll("." + expectedClass), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task SetModeAsync_AfterRender_SwitchesWrapperClass() {
        ThemeService service = RegisterThemeService(ThemeMode.Light);
        IRenderedComponent<DesktopKitThemeProvider> cut = RenderProvider();

        await cut.InvokeAsync(() => service.SetModeAsync(ThemeMode.Dark));

        cut.WaitForState(() => cut.FindAll(".dk-theme-dark").Count == 1);
        Assert.That(cut.FindAll(".dk-theme-dark"), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Render_RecreatedComponent_AppliesExistingPreference() {
        ThemeService service = RegisterThemeService(ThemeMode.Light);
        IRenderedComponent<DesktopKitThemeProvider> first = RenderProvider();
        first.Instance.Dispose();
        await service.SetModeAsync(ThemeMode.Dark);

        IRenderedComponent<DesktopKitThemeProvider> second = RenderProvider();

        Assert.That(second.FindAll(".dk-theme-dark"), Has.Count.EqualTo(1));
    }

    [Test]
    public void Render_PrimaryParameters_AppliedToTheme() {
        RegisterThemeService(ThemeMode.Light);

        IRenderedComponent<DesktopKitThemeProvider> cut = Context.Render<DesktopKitThemeProvider>(parameters => parameters
            .Add(p => p.PrimaryLight, "#2563eb")
            .Add(p => p.PrimaryDark, "#60a5fa")
        );

        MudTheme theme = cut.FindComponent<MudThemeProvider>().Instance.Theme!;
        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#2563eb"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#60a5fa"));
        }
    }

    [Test]
    public void Render_NoPrimaryParameters_UsesDefaults() {
        RegisterThemeService(ThemeMode.Light);

        IRenderedComponent<DesktopKitThemeProvider> cut = Context.Render<DesktopKitThemeProvider>();

        MudTheme theme = cut.FindComponent<MudThemeProvider>().Instance.Theme!;
        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#dc2626"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#fb923c"));
        }
    }

    [Test]
    public void Render_ThemeWithColorParameters_IgnoresColorParameters() {
        RegisterThemeService(ThemeMode.Light);
        MudTheme custom = new() {
            PaletteLight = new PaletteLight { Primary = "#123456" },
            PaletteDark = new PaletteDark { Primary = "#abcdef" }
        };

        IRenderedComponent<DesktopKitThemeProvider> cut = Context.Render<DesktopKitThemeProvider>(parameters => parameters
            .Add(p => p.Theme, custom)
            .Add(p => p.PrimaryLight, "#2563eb")
            .Add(p => p.PrimaryDark, "#60a5fa")
            .Add(p => p.SecondaryLight, "not-a-color")
        );

        MudTheme theme = cut.FindComponent<MudThemeProvider>().Instance.Theme!;
        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.PaletteLight.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#123456"));
            Assert.That(theme.PaletteDark.Primary.ToString(MudColorOutputFormats.Hex), Is.EqualTo("#abcdef"));
        }
    }

    [Test]
    public void Render_UseTraditionalChineseFonts_ThemeProviderReceivesJhengHeiFonts() {
        RegisterThemeService(ThemeMode.Light);

        IRenderedComponent<DesktopKitThemeProvider> cut = Context.Render<DesktopKitThemeProvider>(parameters => parameters
            .Add(p => p.UseTraditionalChineseFonts, true)
        );

        MudTheme theme = cut.FindComponent<MudThemeProvider>().Instance.Theme!;
        using (Assert.EnterMultipleScope()) {
            Assert.That(theme.Typography.Default.FontFamily, Does.Contain("Microsoft JhengHei UI"));
            Assert.That(theme.Typography.H1.FontFamily, Does.Contain("Roboto"));
            Assert.That(theme.Typography.Overline.FontFamily, Does.Contain("Microsoft JhengHei"));
        }
    }

    [Test]
    public void Render_DefaultFonts_ThemeKeepsMudBlazorFonts() {
        RegisterThemeService(ThemeMode.Light);

        IRenderedComponent<DesktopKitThemeProvider> cut = Context.Render<DesktopKitThemeProvider>();

        MudTheme theme = cut.FindComponent<MudThemeProvider>().Instance.Theme!;
        Assert.That(theme.Typography.Default.FontFamily ?? [], Has.None.Contain("Microsoft JhengHei UI"));
    }

    [Test]
    public void Render_ThemeWithFontFlag_IgnoresFontFlagAndKeepsThemeFonts() {
        RegisterThemeService(ThemeMode.Light);
        MudTheme custom = new();

        IRenderedComponent<DesktopKitThemeProvider> cut = Context.Render<DesktopKitThemeProvider>(parameters => parameters
            .Add(p => p.Theme, custom)
            .Add(p => p.UseTraditionalChineseFonts, true)
        );

        MudTheme theme = cut.FindComponent<MudThemeProvider>().Instance.Theme!;
        using (Assert.EnterMultipleScope()) {
            Assert.That(theme, Is.SameAs(custom));
            Assert.That(theme.Typography.Body1.FontFamily ?? [], Has.None.Contain("Microsoft JhengHei"));
        }
    }
    private ThemeService RegisterThemeService(ThemeMode initial) {
        InMemoryPreference store = new(initial);
        ThemeService service = new(store);
        Context.Services.AddSingleton(service);
        return service;
    }

    private IRenderedComponent<DesktopKitThemeProvider> RenderProvider() {
        return Context.Render<DesktopKitThemeProvider>(parameters => parameters
            .Add(p => p.SecondaryLight, "#b02121")
            .Add(p => p.SecondaryDark, "#f97316")
            .AddChildContent("<span>內容</span>")
        );
    }

    private sealed class InMemoryPreference : IThemePreferenceStore {
        private ThemeMode mode;

        public InMemoryPreference(ThemeMode mode) {
            this.mode = mode;
        }

        public ThemeMode Load() {
            return mode;
        }

        public Task SaveAsync(ThemeMode mode, CancellationToken cancellationToken) {
            this.mode = mode;
            return Task.CompletedTask;
        }
    }
}
