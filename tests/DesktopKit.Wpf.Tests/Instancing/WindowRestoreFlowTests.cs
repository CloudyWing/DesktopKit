using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Instancing;

[TestFixture]
public sealed class WindowRestoreFlowTests {
    [Test]
    public void Restore_HiddenAndMinimized_CallsShowNormalizeThenForeground() {
        FakeWindow window = new() { IsVisible = false, IsMinimized = true, ForegroundSucceeds = true };

        WindowRestoreFlow.Restore(window);

        Assert.That(window.Calls, Is.EqualTo(new[] { "Show", "Normalize", "TryForeground" }));
    }

    [Test]
    public void Restore_ForegroundSucceeds_DoesNotToggleTopmost() {
        FakeWindow window = new() { IsVisible = true, ForegroundSucceeds = true };

        WindowRestoreFlow.Restore(window);

        Assert.That(window.TopmostValues, Is.Empty);
    }

    [Test]
    public void Restore_ForegroundFailsAndActivateSucceeds_TogglesTopmostTwiceWithoutFlash() {
        FakeWindow window = new() { IsVisible = true, ForegroundSucceeds = false, ActivateSucceeds = true, InitialTopmost = false };

        WindowRestoreFlow.Restore(window);

        using (Assert.EnterMultipleScope()) {
            Assert.That(window.TopmostValues, Is.EqualTo(new[] { true, false }));
            Assert.That(window.Calls, Does.Not.Contain("Flash"));
            Assert.That(window.Calls, Does.Contain("Activate"));
        }
    }

    [Test]
    public void Restore_ForegroundFailsAndTopmostWasTrue_RestoresOriginalTopmost() {
        FakeWindow window = new() { IsVisible = true, ForegroundSucceeds = false, ActivateSucceeds = true, InitialTopmost = true };

        WindowRestoreFlow.Restore(window);

        Assert.That(window.Topmost, Is.True);
    }

    [Test]
    public void Restore_ForegroundAndActivateFail_FlashesOnce() {
        FakeWindow window = new() { IsVisible = true, ForegroundSucceeds = false, ActivateSucceeds = false };

        WindowRestoreFlow.Restore(window);

        Assert.That(window.Calls.Count(call => call == "Flash"), Is.EqualTo(1));
    }

    [Test]
    public void Restore_VisibleAndNormal_DoesNotCallShowOrNormalize() {
        FakeWindow window = new() { IsVisible = true, IsMinimized = false, ForegroundSucceeds = true };

        WindowRestoreFlow.Restore(window);

        using (Assert.EnterMultipleScope()) {
            Assert.That(window.Calls, Does.Not.Contain("Show"));
            Assert.That(window.Calls, Does.Not.Contain("Normalize"));
        }
    }

    [Test]
    public void Restore_NullWindow_ThrowsArgumentNullException() {
        Assert.Throws<ArgumentNullException>(() => WindowRestoreFlow.Restore(null!));
    }

    private sealed class FakeWindow : IWindowSurface {
        private bool topmost;

        public bool IsVisible { get; init; }

        public bool IsMinimized { get; init; }

        public bool ForegroundSucceeds { get; init; }

        public bool ActivateSucceeds { get; init; }

        public bool InitialTopmost {
            init => topmost = value;
        }

        public List<string> Calls { get; } = [];

        public List<bool> TopmostValues { get; } = [];

        public bool Topmost {
            get => topmost;
            set {
                topmost = value;
                TopmostValues.Add(value);
            }
        }

        public void Show() {
            Calls.Add("Show");
        }

        public void Normalize() {
            Calls.Add("Normalize");
        }

        public bool TryForeground() {
            Calls.Add("TryForeground");
            return ForegroundSucceeds;
        }

        public bool Activate() {
            Calls.Add("Activate");
            return ActivateSucceeds;
        }

        public void Flash() {
            Calls.Add("Flash");
        }
    }
}
