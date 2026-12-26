using System.Windows.Interop;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class DisplayChangeEvaluatorTests {
    private static readonly DisplayMonitor Left = new(-1920, 0, 0, 1080, 144, 144);
    private static readonly DisplayMonitor Primary = new(0, 0, 1920, 1080, 96, 96);

    [Test]
    public void Equals_SameMonitorsInDifferentOrder_ReturnsTrue() {
        DisplayConfiguration first = new([Left, Primary]);
        DisplayConfiguration second = new([Primary, Left]);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(second));
            Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
        }
    }

    [TestCase(1920, 96u)]
    [TestCase(2560, 144u)]
    public void Equals_BoundsOrDpiDiffer_ReturnsFalse(int right, uint dpi) {
        DisplayConfiguration first = new([new DisplayMonitor(0, 0, 2560, 1080, 96, 96)]);
        DisplayConfiguration second = new([new DisplayMonitor(0, 0, right, 1080, dpi, dpi)]);

        Assert.That(first, Is.Not.EqualTo(second));
    }

    [Test]
    public void TryRead_CurrentSystem_ReturnsEqualSnapshots() {
        DisplayConfiguration? first = DisplayConfiguration.TryRead();
        DisplayConfiguration? second = DisplayConfiguration.TryRead();

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.EqualTo(first));
        }
    }

    [Test]
    public void Evaluate_BaselineNotCaptured_ReturnsConfigurationUnknown() {
        DisplayChangeEvaluator sut = new(() => new DisplayConfiguration([Primary]), () => true, () => true);

        Assert.That(sut.Evaluate(), Is.EqualTo(DisplayChangeVerdict.ConfigurationUnknown));
    }

    [Test]
    public void CaptureBaseline_ReadThrows_DoesNotThrow() {
        DisplayChangeEvaluator sut = new(
            () => throw new InvalidOperationException("display"),
            () => true,
            () => true
        );

        Assert.DoesNotThrow(sut.CaptureBaseline);
    }

    [Test]
    public void ReadFrontBufferAvailable_ControlWithImage_ReturnsImageState() {
        ControlWithImage control = new();

        bool? actual = CompositionFrameSource.ReadFrontBufferAvailable(control);

        Assert.That(actual, Is.EqualTo(control.Expected));
    }

    [Test]
    public void ReadFrontBufferAvailable_ControlWithoutImage_ReturnsNull() {
        bool? actual = CompositionFrameSource.ReadFrontBufferAvailable(new object());

        Assert.That(actual, Is.Null);
    }

    private sealed class ControlWithImage {
        private readonly D3DImage _d3dImage = new();

        public bool Expected => _d3dImage.IsFrontBufferAvailable;
    }
}
