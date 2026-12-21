using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.TitleBar;

[TestFixture]
public sealed class TitleBarThemeCoreTests {
    private bool systemIsDark;
    private bool applySucceeds;
    private List<bool> applied = null!;

    [SetUp]
    public void SetUp() {
        systemIsDark = false;
        applySucceeds = true;
        applied = [];
    }

    [Test]
    public void SetTheme_BeforeHandle_DoesNotApplyUntilHandleAvailable() {
        TitleBarThemeCore sut = CreateSut();

        sut.SetTheme(TitleBarTheme.Dark);
        int callsBeforeHandle = applied.Count;
        sut.OnHandleAvailable();

        using (Assert.EnterMultipleScope()) {
            Assert.That(callsBeforeHandle, Is.EqualTo(0));
            Assert.That(applied, Is.EqualTo(new[] { true }));
        }
    }

    [Test]
    public void OnHandleAvailable_AppliesCurrentResolvedValue() {
        systemIsDark = true;
        TitleBarThemeCore sut = CreateSut();

        sut.OnHandleAvailable();

        Assert.That(applied, Is.EqualTo(new[] { true }));
    }

    [Test]
    public void SetTheme_AfterHandle_AppliesResolvedValue() {
        TitleBarThemeCore sut = CreateSut();
        sut.OnHandleAvailable();

        sut.SetTheme(TitleBarTheme.Dark);
        sut.SetTheme(TitleBarTheme.Light);

        Assert.That(applied, Is.EqualTo(new[] { false, true, false }));
    }

    [Test]
    public void OnSystemThemeChanged_ThemeIsSystem_AppliesNewValue() {
        TitleBarThemeCore sut = CreateSut();
        sut.OnHandleAvailable();

        systemIsDark = true;
        sut.OnSystemThemeChanged();

        using (Assert.EnterMultipleScope()) {
            Assert.That(applied, Is.EqualTo(new[] { false, true }));
            Assert.That(sut.IsDark, Is.True);
        }
    }

    [Test]
    public void SetTheme_SameResolvedValueAgain_DoesNotApplyAgain() {
        TitleBarThemeCore sut = CreateSut();
        sut.OnHandleAvailable();

        sut.SetTheme(TitleBarTheme.Dark);
        sut.SetTheme(TitleBarTheme.Dark);

        Assert.That(applied, Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void SetTheme_PreviousApplyFailed_RetriesEvenIfSameValue() {
        applySucceeds = false;
        TitleBarThemeCore sut = CreateSut();
        sut.OnHandleAvailable();
        sut.SetTheme(TitleBarTheme.Dark);

        applySucceeds = true;
        sut.SetTheme(TitleBarTheme.Dark);
        sut.SetTheme(TitleBarTheme.Dark);

        Assert.That(applied, Is.EqualTo(new[] { false, true, true }));
    }

    [Test]
    public void IsDark_ReflectsResolvedValue() {
        systemIsDark = true;
        TitleBarThemeCore sut = CreateSut();

        bool initial = sut.IsDark;
        sut.SetTheme(TitleBarTheme.Light);

        using (Assert.EnterMultipleScope()) {
            Assert.That(initial, Is.True);
            Assert.That(sut.IsDark, Is.False);
        }
    }

    [Test]
    public void NeedsSystemSubscription_OnlyWhenThemeIsSystem() {
        TitleBarThemeCore sut = CreateSut();
        bool initial = sut.NeedsSystemSubscription;
        sut.SetTheme(TitleBarTheme.Dark);
        bool dark = sut.NeedsSystemSubscription;
        sut.SetTheme(TitleBarTheme.System);
        bool system = sut.NeedsSystemSubscription;
        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(initial, Is.True);
            Assert.That(dark, Is.False);
            Assert.That(system, Is.True);
            Assert.That(sut.NeedsSystemSubscription, Is.False);
        }
    }

    [TestCase(TitleBarTheme.Light)]
    [TestCase(TitleBarTheme.Dark)]
    public void OnSystemThemeChanged_ThemeIsLightOrDark_DoesNotApply(TitleBarTheme theme) {
        TitleBarThemeCore sut = CreateSut();
        sut.OnHandleAvailable();
        sut.SetTheme(theme);
        int callsBefore = applied.Count;

        systemIsDark = true;
        sut.OnSystemThemeChanged();

        Assert.That(applied, Has.Count.EqualTo(callsBefore));
    }

    [Test]
    public void SetTheme_AfterDispose_DoesNotApply() {
        TitleBarThemeCore sut = CreateSut();
        sut.OnHandleAvailable();
        sut.Dispose();
        int callsBefore = applied.Count;

        sut.SetTheme(TitleBarTheme.Dark);
        sut.OnSystemThemeChanged();

        Assert.That(applied, Has.Count.EqualTo(callsBefore));
    }

    [Test]
    public void SetTheme_UndefinedValue_ThrowsArgumentOutOfRangeException() {
        TitleBarThemeCore sut = CreateSut();

        Assert.Throws<ArgumentOutOfRangeException>(() => sut.SetTheme((TitleBarTheme)99));
    }

    private TitleBarThemeCore CreateSut() {
        return new TitleBarThemeCore(
            () => systemIsDark,
            isDark => {
                applied.Add(isDark);
                return applySucceeds;
            }
        );
    }
}
