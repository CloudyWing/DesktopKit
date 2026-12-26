using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using CloudyWing.DesktopKit.Wpf.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Wpf;
using NSubstitute;
using NUnit.Framework;
using ContainerVisual = Windows.UI.Composition.ContainerVisual;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class CompositionFrameSourceTests {
    [Test]
    public void ReferencedWebView2_HasExpectedPrivateFields() {
        FieldInfo? image = CompositionFrameSource.FindField(typeof(WebView2CompositionControl), "_d3dImage");
        FieldInfo? visual = CompositionFrameSource.FindField(typeof(WebView2CompositionControl), "_wincompWebViewVisual");
        FieldInfo? counter = image is null ? null : CompositionFrameSource.FindField(image.FieldType, "_fpsCount");

        using (Assert.EnterMultipleScope()) {
            Assert.That(typeof(D3DImage).IsAssignableFrom(image?.FieldType), Is.True);
            Assert.That(visual?.FieldType, Is.EqualTo(typeof(ContainerVisual)));
            Assert.That(counter?.FieldType, Is.EqualTo(typeof(long)));
        }
    }

    [Test]
    public void TryCreate_FieldsMissing_ReturnsNull() {
        Assert.That(CompositionFrameSource.TryCreate(new Border(), () => true), Is.Null);
    }

    [Test]
    public void TryCreate_FieldsNull_ReturnsNull() {
        Assert.That(CompositionFrameSource.TryCreate(new NullFieldsControl(), () => true), Is.Null);
    }

    [Test]
    public void TryCreate_FieldTypeMismatch_ReturnsNull() {
        Assert.That(CompositionFrameSource.TryCreate(new WrongTypeControl(), () => true), Is.Null);
    }

    [Test]
    public void CreateCounter_FieldMissing_ReturnsNull() {
        Assert.That(CompositionFrameSource.CreateCounter(new TestImage()) is null, Is.True);
    }

    [Test]
    public void CreateCounter_FieldTypeMismatch_ReturnsNull() {
        Assert.That(CompositionFrameSource.CreateCounter(new IntCounterImage()) is null, Is.True);
    }

    [Test]
    public void CreateCounter_LongField_ReadsCurrentValue() {
        LongCounterImage image = new();
        Func<long>? sut = CompositionFrameSource.CreateCounter(image);
        image.Arrive();

        Assert.That(sut?.Invoke(), Is.EqualTo(1));
    }

    [TestCase(100, true, true, true)]
    [TestCase(0, true, true, false)]
    [TestCase(100, true, false, false)]
    [TestCase(100, false, true, false)]
    public void IsFrameAccepted_ReturnsExpected(int pixelWidth, bool isAvailable, bool wasAvailable, bool expected) {
        Assert.That(CompositionFrameSource.IsFrameAccepted(pixelWidth, isAvailable, wasAvailable), Is.EqualTo(expected));
    }

    [TestCase(1f, 0.999f)]
    [TestCase(0.999f, 1f)]
    [TestCase(0.5f, null)]
    public void GetRedrawOpacity_ReturnsExpected(float current, float? expected) {
        Assert.That(CompositionFrameSource.GetRedrawOpacity(current), Is.EqualTo(expected));
    }

    [Test]
    public void ContentChanged_ImageWithoutContent_ReportsNotAccepted() {
        TestImage image = new();
        using CompositionFrameSource sut = CreateSut(image);
        List<bool> notifications = [];
        sut.ContentChanged += notifications.Add;

        image.Touch();

        Assert.That(notifications, Is.EqualTo(new[] { false }));
    }

    [Test]
    public void TryProbeLock_LockedImage_ReturnsFalseAndKeepsLockBalanced() {
        TestImage image = new();
        using CompositionFrameSource sut = CreateSut(image);

        image.Lock();
        bool whileLocked = sut.TryProbeLock();
        image.Unlock();
        bool first = sut.TryProbeLock();
        bool second = sut.TryProbeLock();

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileLocked, Is.False);
            Assert.That(first, Is.True);
            Assert.That(second, Is.True);
            Assert.Throws<InvalidOperationException>(image.Unlock);
        }
    }

    [Test]
    public void Dispose_Unsubscribes_AndDropsReferences() {
        TestImage image = new();
        CompositionFrameSource sut = CreateSut(image);
        int notifications = 0;
        sut.ContentChanged += _ => notifications++;

        sut.Dispose();
        image.Touch();

        using (Assert.EnterMultipleScope()) {
            Assert.That(notifications, Is.Zero);
            Assert.That(sut.IsPresentable, Is.False);
            Assert.Throws<ObjectDisposedException>(() => _ = sut.ArrivedCount);
        }
    }

    [Test]
    public void CreateFrameMonitor_Disabled_ReturnsNullWithoutInspectingControl() {
        ILogger<BlazorWebViewHost> logger = CreateLogger();
        using BlazorWebViewHost host = CreateHost(logger, false);

        FrameLossMonitor? monitor = host.CreateFrameMonitor(new Border());

        using (Assert.EnterMultipleScope()) {
            Assert.That(monitor, Is.Null);
            Assert.That(logger.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ILogger.Log)), Is.Zero);
        }
    }

    [Test]
    public void CreateFrameMonitor_Unsupported_WarnsOncePerHost() {
        ILogger<BlazorWebViewHost> logger = CreateLogger();
        using BlazorWebViewHost host = CreateHost(logger, true);

        FrameLossMonitor? first = host.CreateFrameMonitor(new Border());
        FrameLossMonitor? second = host.CreateFrameMonitor(new Border());

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.Null);
            Assert.That(second, Is.Null);
            Assert.That(logger.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ILogger.Log)), Is.EqualTo(1));
        }
    }

    private static CompositionFrameSource CreateSut(D3DImage image) {
        return new CompositionFrameSource(new Border(), image, () => 0, () => { }, () => true);
    }

    private static ILogger<BlazorWebViewHost> CreateLogger() {
        ILogger<BlazorWebViewHost> logger = Substitute.For<ILogger<BlazorWebViewHost>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        return logger;
    }

    private static BlazorWebViewHost CreateHost(ILogger<BlazorWebViewHost> logger, bool isFrameRecoveryEnabled) {
        WebViewHostOptions options = new() {
            RootComponentType = typeof(FakeRootComponent),
            IsFrameRecoveryEnabled = isFrameRecoveryEnabled
        };
        return new BlazorWebViewHost(new Grid(), new ServiceCollection().BuildServiceProvider(), options, logger);
    }

    private sealed class IntCounterImage : D3DImage {
        private readonly int _fpsCount = 1;

        public override string ToString() => $"{_fpsCount}";
    }

    private sealed class LongCounterImage : D3DImage {
        private long _fpsCount;

        public void Arrive() {
            _fpsCount++;
        }

        public override string ToString() => $"{_fpsCount}";
    }

    private sealed class TestImage : D3DImage {
        private static readonly DependencyProperty revisionProperty =
            DependencyProperty.Register("Revision", typeof(int), typeof(TestImage));

        // Freezable 的任何相依屬性改變都會引發 Changed，不需要實際的繪圖裝置。
        public void Touch() {
            SetValue(revisionProperty, (int)GetValue(revisionProperty) + 1);
        }
    }

    private sealed class NullFieldsControl : FrameworkElement {
        private readonly D3DImage? _d3dImage = null;
        private readonly ContainerVisual? _wincompWebViewVisual = null;

        public override string ToString() => $"{_d3dImage}{_wincompWebViewVisual}";
    }

    private sealed class WrongTypeControl : FrameworkElement {
        private readonly string _d3dImage = "image";
        private readonly string _wincompWebViewVisual = "visual";

        public override string ToString() => _d3dImage + _wincompWebViewVisual;
    }
}
