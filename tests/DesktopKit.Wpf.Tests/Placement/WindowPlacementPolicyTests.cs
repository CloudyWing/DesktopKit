using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Placement;

[TestFixture]
internal sealed class WindowPlacementPolicyTests {
    private static readonly MonitorInfo Primary = new(new PixelRect(0, 0, 1920, 1040), 96);
    private static readonly MonitorInfo Left = new(new PixelRect(-1920, 0, 1920, 1040), 96);

    [Test]
    public void Resolve_FullyInsideSingleMonitor_AppliesSavedBounds() {
        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(100, 100, 800, 600), Monitors(Primary), null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.ApplyBounds, Is.True);
            Assert.That(result.Bounds, Is.EqualTo(new PixelRect(100, 100, 800, 600)));
            Assert.That(result.Maximize, Is.False);
        }
    }

    [Test]
    public void Resolve_OnSecondMonitorWithNegativeCoordinates_AppliesSavedBounds() {
        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(-1500, 50, 800, 600), Monitors(Primary, Left), null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.ApplyBounds, Is.True);
            Assert.That(result.Bounds.X, Is.EqualTo(-1500));
        }
    }

    [Test]
    public void Resolve_TitleBarPartiallyOffScreenButVisibleEnough_Applies() {
        // 探測區與工作區的交集剛好 100 乘 20。
        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(-700, -20, 800, 600), Monitors(Primary), null);

        Assert.That(result.ApplyBounds, Is.True);
    }

    [Test]
    public void Resolve_SavedDpiDifferentFromMonitor_ScalesSizeAndKeepsPosition() {
        MonitorInfo highDpi = new(new PixelRect(0, 0, 3840, 2160), 144);

        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(100, 100, 800, 600, 96), Monitors(highDpi), null);

        Assert.That(result.Bounds, Is.EqualTo(new PixelRect(100, 100, 1200, 900)));
    }

    [Test]
    public void Resolve_SameDpi_DoesNotScale() {
        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(100, 100, 800, 600, 96), Monitors(Primary), null);

        Assert.That(result.Bounds, Is.EqualTo(new PixelRect(100, 100, 800, 600)));
    }

    [Test]
    public void Resolve_UnknownSavedDpi_DoesNotScale() {
        MonitorInfo highDpi = new(new PixelRect(0, 0, 3840, 2160), 144);

        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(100, 100, 800, 600, 0), Monitors(highDpi), null);

        Assert.That(result.Bounds, Is.EqualTo(new PixelRect(100, 100, 800, 600)));
    }

    [Test]
    public void Resolve_FixedSize_UsesFixedSizeAndKeepsPosition() {
        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(100, 100, 800, 600), Monitors(Primary), (400, 300));

        Assert.That(result.Bounds, Is.EqualTo(new PixelRect(100, 100, 400, 300)));
    }

    [Test]
    public void Resolve_IsMaximizedWithValidBounds_ApplyBoundsAndMaximize() {
        WindowPlacementSettings settings = Saved(100, 100, 800, 600);
        settings.IsMaximized = true;

        PlacementDecision result = WindowPlacementPolicy.Resolve(settings, Monitors(Primary), null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.ApplyBounds, Is.True);
            Assert.That(result.Maximize, Is.True);
        }
    }

    [Test]
    public void Resolve_IsMaximizedWithoutBounds_MaximizeOnly() {
        WindowPlacementSettings settings = new() { IsMaximized = true };

        PlacementDecision result = WindowPlacementPolicy.Resolve(settings, Monitors(Primary), null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.ApplyBounds, Is.False);
            Assert.That(result.Maximize, Is.True);
        }
    }

    [Test]
    public void Resolve_LargeValuesNearLimits_DoesNotOverflow() {
        MonitorInfo highDpi = new(new PixelRect(0, 0, 3840, 2160), 480);

        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(0, 0, 32767, 32767, 1), Monitors(highDpi), null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.ApplyBounds, Is.True);
            Assert.That(result.Bounds.Width, Is.EqualTo(32767 * 480));
        }
    }

    [TestCaseSource(nameof(InvalidSettings))]
    public void Resolve_InvalidSavedValues_ApplyBoundsIsFalse(WindowPlacementSettings settings) {
        PlacementDecision result = WindowPlacementPolicy.Resolve(settings, Monitors(Primary), null);

        Assert.That(result.ApplyBounds, Is.False);
    }

    [Test]
    public void Resolve_MonitorUnplugged_ReturnsDefaultPosition() {
        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(100, 100, 800, 600), _ => null, null);

        Assert.That(result.ApplyBounds, Is.False);
    }

    [TestCase(-701, 100, "寬度 99")]
    [TestCase(100, -21, "高度 19")]
    public void Resolve_TitleBarJustBelowVisibleThreshold_ReturnsDefaultPosition(int left, int top, string description) {
        PlacementDecision result = WindowPlacementPolicy.Resolve(Saved(left, top, 800, 600), Monitors(Primary), null);

        Assert.That(result.ApplyBounds, Is.False, description);
    }

    [Test]
    public void Resolve_WindowFullyOffScreenButMaximized_NoBoundsMaximizeOnly() {
        WindowPlacementSettings settings = Saved(5000, 5000, 800, 600);
        settings.IsMaximized = true;

        PlacementDecision result = WindowPlacementPolicy.Resolve(settings, Monitors(Primary), null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.ApplyBounds, Is.False);
            Assert.That(result.Maximize, Is.True);
        }
    }

    private static IEnumerable<TestCaseData> InvalidSettings() {
        yield return new TestCaseData(new WindowPlacementSettings { Top = 0, Width = 800, Height = 600 }).SetArgDisplayNames("LeftNull");
        yield return new TestCaseData(new WindowPlacementSettings { Left = 0, Width = 800, Height = 600 }).SetArgDisplayNames("TopNull");
        yield return new TestCaseData(Saved(0, 0, 0, 600)).SetArgDisplayNames("WidthZero");
        yield return new TestCaseData(Saved(0, 0, -5, 600)).SetArgDisplayNames("WidthNegative");
        yield return new TestCaseData(Saved(0, 0, 800, 32768)).SetArgDisplayNames("HeightTooLarge");
        yield return new TestCaseData(Saved(int.MinValue, 0, 800, 600)).SetArgDisplayNames("LeftMinValue");
        yield return new TestCaseData(Saved(0, 100001, 800, 600)).SetArgDisplayNames("TopOverLimit");
    }

    private static WindowPlacementSettings Saved(int left, int top, int width, int height, int dpi = 96) {
        return new WindowPlacementSettings { Left = left, Top = top, Width = width, Height = height, Dpi = dpi };
    }

    private static Func<PixelRect, MonitorInfo?> Monitors(params MonitorInfo[] monitors) {
        return probe => {
            foreach (MonitorInfo monitor in monitors) {
                (long width, long height) = probe.IntersectionWith(monitor.WorkArea);
                if (width > 0 && height > 0) {
                    return monitor;
                }
            }

            return null;
        };
    }
}
