using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WindowRestoreRebuildTriggerTests {
    [Test]
    public void OnVisibilityChanged_StartedHiddenThenFirstShow_ReturnsFalse() {
        WindowRestoreRebuildTrigger sut = new(false);

        Assert.That(sut.OnVisibilityChanged(true), Is.False);
    }

    [Test]
    public void OnVisibilityChanged_StartedVisibleThenHiddenThenShown_ReturnsTrueOnce() {
        WindowRestoreRebuildTrigger sut = new(true);

        bool hidden = sut.OnVisibilityChanged(false);
        bool shown = sut.OnVisibilityChanged(true);
        bool shownAgain = sut.OnVisibilityChanged(true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(hidden, Is.False);
            Assert.That(shown, Is.True);
            Assert.That(shownAgain, Is.False);
        }
    }

    [Test]
    public void OnVisibilityChanged_HiddenShownRepeatedly_ReturnsTrueEachRestore() {
        WindowRestoreRebuildTrigger sut = new(true);

        bool[] results = [
            sut.OnVisibilityChanged(false),
            sut.OnVisibilityChanged(true),
            sut.OnVisibilityChanged(false),
            sut.OnVisibilityChanged(true)
        ];

        Assert.That(results, Is.EqualTo(new[] { false, true, false, true }));
    }

    [Test]
    public void OnVisibilityChanged_ShownTwiceWithoutHiding_ReturnsFalseSecondTime() {
        WindowRestoreRebuildTrigger sut = new(true);

        Assert.That(sut.OnVisibilityChanged(true), Is.False);
    }

    [Test]
    public void OnVisibilityChanged_HiddenTwiceThenShown_ReturnsTrueOnce() {
        WindowRestoreRebuildTrigger sut = new(true);

        bool[] results = [
            sut.OnVisibilityChanged(false),
            sut.OnVisibilityChanged(false),
            sut.OnVisibilityChanged(true)
        ];

        Assert.That(results, Is.EqualTo(new[] { false, false, true }));
    }

    [Test]
    public void OnVisibilityChanged_WithTriggerRestoredFromHidden_TriggersOnceWithSkipDelay() {
        WindowRestoreRebuildTrigger sut = new(true);
        List<(string Reason, bool SkipDelay)> calls = [];

        sut.OnVisibilityChanged(false, (reason, skipDelay) => calls.Add((reason, skipDelay)));
        sut.OnVisibilityChanged(true, (reason, skipDelay) => calls.Add((reason, skipDelay)));

        Assert.That(calls, Is.EqualTo(new[] { (nameof(RecoveryTriggers.WindowRestoredFromHidden), true) }));
    }

    [Test]
    public void OnVisibilityChanged_WithTriggerNotRestored_DoesNotTrigger() {
        WindowRestoreRebuildTrigger sut = new(false);
        int calls = 0;

        sut.OnVisibilityChanged(true, (_, _) => calls++);
        sut.OnVisibilityChanged(false, (_, _) => calls++);
        sut.OnVisibilityChanged(false, (_, _) => calls++);

        Assert.That(calls, Is.EqualTo(0));
    }

    [Test]
    public void OnVisibilityChanged_StartedHiddenShownHiddenShown_ReturnsFalseThenTrue() {
        WindowRestoreRebuildTrigger sut = new(false);

        bool[] results = [
            sut.OnVisibilityChanged(true),
            sut.OnVisibilityChanged(false),
            sut.OnVisibilityChanged(true)
        ];

        Assert.That(results, Is.EqualTo(new[] { false, false, true }));
    }
}
