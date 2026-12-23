using System.IO;
using System.Windows;
using System.Windows.Interop;
using CloudyWing.DesktopKit.Hosting.Tests.Support;
using CloudyWing.DesktopKit.Testing.Desktop;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Testing;

[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class PresentationSignalWriterTests {
    private string directory = null!;
    private string markerPath = null!;
    private string signalPath = null!;

    [SetUp]
    public void SetUp() {
        directory = HostTestHelpers.CreateTemporaryDirectory();
        markerPath = Path.Combine(directory, "marker.json");
        signalPath = markerPath + PresentationSignal.PathSuffix;
    }

    [TearDown]
    public void TearDown() {
        if (Directory.Exists(directory)) {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void PathSuffix_BothProjects_AreTheSame() {
        Assert.That(PresentationSignalWriter.PathSuffix, Is.EqualTo(PresentationSignal.PathSuffix));
    }

    [Test]
    public void TryWrite_NoWindow_WritesOnlySignalFileWithHiddenState() {
        new PresentationSignalWriter(markerPath).TryWrite(null);

        using (Assert.EnterMultipleScope()) {
            Assert.That(Directory.GetFiles(directory), Is.EqualTo(new[] { signalPath }));
            Assert.That(ReadSignal(), Is.EqualTo(new PresentationSignal(DesktopWindowState.Hidden, 0, false)));
            Assert.That(File.ReadAllText(signalPath), Does.Contain($"\"processId\":{Environment.ProcessId}"));
        }
    }

    [Test]
    public void TryWrite_WindowNeverShown_DoesNotCreateHandle() {
        Window window = new();
        try {
            new PresentationSignalWriter(markerPath).TryWrite(window);

            using (Assert.EnterMultipleScope()) {
                Assert.That(ReadSignal(), Is.EqualTo(new PresentationSignal(DesktopWindowState.Hidden, 0, false)));
                Assert.That(new WindowInteropHelper(window).Handle, Is.EqualTo((nint)0));
            }
        } finally {
            window.Close();
        }
    }

    [TestCase(WindowStyle.SingleBorderWindow, true)]
    [TestCase(WindowStyle.ToolWindow, true)]
    [TestCase(WindowStyle.SingleBorderWindow, false)]
    public void TryWrite_WindowShownLater_RewritesSignalWithHandle(WindowStyle style, bool showInTaskbar) {
        Window window = new() { Width = 200, Height = 100, ShowActivated = false, ShowInTaskbar = showInTaskbar, WindowStyle = style };
        try {
            new PresentationSignalWriter(markerPath).TryWrite(window);

            window.Show();

            Assert.That(ReadSignal(), Is.EqualTo(new PresentationSignal(DesktopWindowState.Hidden, new WindowInteropHelper(window).Handle, true)));
        } finally {
            window.Close();
        }
    }

    [Test]
    public void TryWrite_FirstWriteAndRewrite_MarkOnlyRewriteAsHandleCreatedLater() {
        Window window = new() { Width = 200, Height = 100, ShowActivated = false, ShowInTaskbar = false };
        try {
            new PresentationSignalWriter(markerPath).TryWrite(window);
            string first = File.ReadAllText(signalPath);

            window.Show();

            using (Assert.EnterMultipleScope()) {
                Assert.That(first, Does.Contain("\"handleCreatedAfterPresentation\":false"));
                Assert.That(File.ReadAllText(signalPath), Does.Contain("\"handleCreatedAfterPresentation\":true"));
            }
        } finally {
            window.Close();
        }
    }

    [TestCase(WindowState.Minimized, DesktopWindowState.Minimized)]
    [TestCase(WindowState.Normal, DesktopWindowState.Visible)]
    public void TryWrite_WindowShown_WritesStateAndHandle(WindowState windowState, DesktopWindowState expected) {
        Window window = new() { Width = 200, Height = 100, ShowActivated = false, ShowInTaskbar = false, WindowState = windowState };
        try {
            window.Show();

            new PresentationSignalWriter(markerPath).TryWrite(window);

            Assert.That(ReadSignal(), Is.EqualTo(new PresentationSignal(expected, new WindowInteropHelper(window).Handle, false)));
        } finally {
            window.Close();
        }
    }

    [Test]
    public void TryWrite_DirectoryMissing_DoesNotThrowAndLogsWarning() {
        ListLogger<PresentationSignalWriter> logger = new();
        PresentationSignalWriter sut = new(Path.Combine(directory, "missing", "marker.json"), logger);

        Assert.DoesNotThrow(() => sut.TryWrite(null));

        Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
    }

    private PresentationSignal ReadSignal() {
        return PresentationSignal.Parse(File.ReadAllBytes(signalPath));
    }
}
