using System.Windows;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.TitleBar;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class TitleBarThemeControllerTests {
    [Test]
    public void Constructor_WindowWithoutHandle_DoesNotThrowAndKeepsTheme() {
        Window window = new();
        TitleBarThemeController? sut = null;

        using (Assert.EnterMultipleScope()) {
            Assert.DoesNotThrow(() => sut = new TitleBarThemeController(window));
            Assert.That(sut!.Theme, Is.EqualTo(TitleBarTheme.System));
        }

        sut!.Dispose();
    }

    [Test]
    public void Dispose_CalledTwice_DoesNotThrow() {
        TitleBarThemeController sut = new(new Window());

        using (Assert.EnterMultipleScope()) {
            Assert.DoesNotThrow(sut.Dispose);
            Assert.DoesNotThrow(sut.Dispose);
        }
    }

    [Test]
    public void Theme_SetUndefinedValue_ThrowsArgumentOutOfRangeException() {
        using TitleBarThemeController sut = new(new Window());

        Assert.Throws<ArgumentOutOfRangeException>(() => sut.Theme = (TitleBarTheme)99);
    }

    [Test]
    public void Theme_SetLightAndDark_UpdatesThemeAndIsDark() {
        using TitleBarThemeController sut = new(new Window());

        sut.Theme = TitleBarTheme.Dark;
        bool dark = sut.IsDark;
        sut.Theme = TitleBarTheme.Light;

        using (Assert.EnterMultipleScope()) {
            Assert.That(dark, Is.True);
            Assert.That(sut.IsDark, Is.False);
            Assert.That(sut.Theme, Is.EqualTo(TitleBarTheme.Light));
        }
    }

    [Test]
    public void Constructor_NullWindow_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => new TitleBarThemeController(null!));
    }
}
