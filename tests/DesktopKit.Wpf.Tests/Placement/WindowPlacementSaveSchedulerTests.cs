using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Placement;

[TestFixture]
public sealed class WindowPlacementSaveSchedulerTests {
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(1);

    [Test]
    public void NotifyChanged_AfterDelay_InvokesCallbackOnce() {
        FakeTimeProvider time = new();
        int calls = 0;
        using WindowPlacementSaveScheduler sut = new(time, Delay, () => calls++);

        sut.NotifyChanged();
        time.Advance(Delay);
        time.Advance(Delay);

        Assert.That(calls, Is.EqualTo(1));
    }

    [Test]
    public void NotifyChanged_RepeatedWithinDelay_ResetsDeadlineAndInvokesOnce() {
        FakeTimeProvider time = new();
        int calls = 0;
        using WindowPlacementSaveScheduler sut = new(time, Delay, () => calls++);

        sut.NotifyChanged();
        time.Advance(TimeSpan.FromMilliseconds(600));
        sut.NotifyChanged();
        time.Advance(TimeSpan.FromMilliseconds(600));
        int beforeDeadline = calls;
        time.Advance(TimeSpan.FromMilliseconds(400));

        using (Assert.EnterMultipleScope()) {
            Assert.That(beforeDeadline, Is.EqualTo(0));
            Assert.That(calls, Is.EqualTo(1));
        }
    }

    [Test]
    public void NotifyChanged_AfterCallback_SchedulesAgain() {
        FakeTimeProvider time = new();
        int calls = 0;
        using WindowPlacementSaveScheduler sut = new(time, Delay, () => calls++);

        sut.NotifyChanged();
        time.Advance(Delay);
        sut.NotifyChanged();
        time.Advance(Delay);

        Assert.That(calls, Is.EqualTo(2));
    }

    [Test]
    public void Dispose_BeforeDue_NeverInvokes() {
        FakeTimeProvider time = new();
        int calls = 0;
        WindowPlacementSaveScheduler sut = new(time, Delay, () => calls++);

        sut.NotifyChanged();
        sut.Dispose();
        sut.NotifyChanged();
        time.Advance(Delay);

        Assert.That(calls, Is.EqualTo(0));
    }
}
