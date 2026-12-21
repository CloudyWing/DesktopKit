using System.Windows;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Hosting.Tests.Recovery;

[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class MainWindowStateTrackerTests {
    [Test]
    public void IsHiddenOrMinimized_WindowNeverShown_IsTrue() {
        Window window = new();
        using MainWindowStateTracker sut = new(window);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsHiddenOrMinimized, Is.True);
            Assert.That(sut.IsClosed, Is.False);
        }
    }

    [Test]
    public void IsHiddenOrMinimized_ShownThenMinimizedThenRestoredThenHidden_FollowsWindowState() {
        Window window = CreateShownWindow();
        using MainWindowStateTracker sut = new(window);
        bool shown = sut.IsHiddenOrMinimized;

        window.WindowState = WindowState.Minimized;
        bool minimized = sut.IsHiddenOrMinimized;
        window.WindowState = WindowState.Normal;
        bool restored = sut.IsHiddenOrMinimized;
        window.Hide();
        bool hidden = sut.IsHiddenOrMinimized;
        window.Close();

        using (Assert.EnterMultipleScope()) {
            Assert.That(shown, Is.False);
            Assert.That(minimized, Is.True);
            Assert.That(restored, Is.False);
            Assert.That(hidden, Is.True);
        }
    }

    [Test]
    public void IsClosed_AfterWindowClosed_IsTrueAndReadableFromAnotherThread() {
        Window window = CreateShownWindow();
        using MainWindowStateTracker sut = new(window);

        window.Close();
        bool fromOtherThread = Task.Run(() => sut.IsClosed).GetAwaiter().GetResult();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsClosed, Is.True);
            Assert.That(fromOtherThread, Is.True);
        }
    }

    [Test]
    public void Dispose_Called_StopsTrackingLaterChanges() {
        Window window = CreateShownWindow();
        MainWindowStateTracker sut = new(window);
        sut.Dispose();

        window.WindowState = WindowState.Minimized;
        window.Close();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsHiddenOrMinimized, Is.False);
            Assert.That(sut.IsClosed, Is.False);
        }
    }

    [Test]
    public void Constructor_NullWindow_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => _ = new MainWindowStateTracker(null!));
    }

    private static Window CreateShownWindow() {
        Window window = new() {
            ShowInTaskbar = false,
            Width = 100,
            Height = 100,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000
        };
        window.Show();
        return window;
    }
}
