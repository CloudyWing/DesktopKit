using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewRebuildSchedulerImmediateTests {
    private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BusyRecheck = TimeSpan.FromSeconds(3);

    private FakeTimeProvider time = null!;
    private List<IReadOnlyList<string>> rebuilds = null!;
    private Func<IReadOnlyList<string>, Task> rebuild = null!;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        rebuilds = [];
        rebuild = reasons => {
            rebuilds.Add(reasons);
            return Task.CompletedTask;
        };
    }

    [Test]
    public void Trigger_SkipDelayAfterDebouncedTrigger_RebuildsWithoutAdvancingTimeAndMergesBothReasons() {
        WebViewRebuildScheduler sut = CreateSut();
        sut.Trigger("debounced");

        sut.Trigger("now", skipDelay: true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { "debounced", "now" }));
        }

        sut.Stop();
    }

    [Test]
    public void Trigger_SkipDelayWhileRebuilding_FollowUpRebuildStillWaitsForDebounce() {
        TaskCompletionSource firstRebuild = new();
        int calls = 0;
        rebuild = reasons => {
            rebuilds.Add(reasons);
            return calls++ == 0 ? firstRebuild.Task : Task.CompletedTask;
        };
        WebViewRebuildScheduler sut = CreateSut();
        sut.Trigger("first", skipDelay: true);

        sut.Trigger("second", skipDelay: true);
        firstRebuild.SetResult();
        int countRightAfter = rebuilds.Count;
        time.Advance(TimeSpan.FromSeconds(2.9));
        int countBeforeDebounce = rebuilds.Count;
        time.Advance(TimeSpan.FromSeconds(0.1));

        using (Assert.EnterMultipleScope()) {
            Assert.That(countRightAfter, Is.EqualTo(1));
            Assert.That(countBeforeDebounce, Is.EqualTo(1));
            Assert.That(rebuilds, Has.Count.EqualTo(2));
            Assert.That(rebuilds[1], Is.EqualTo(new[] { "second" }));
        }

        sut.Stop();
    }

    private WebViewRebuildScheduler CreateSut() {
        return new WebViewRebuildScheduler(
            time,
            Debounce,
            BusyRecheck,
            () => false,
            () => true,
            reasons => rebuild(reasons),
            action => action(),
            new ListLogger<WebViewRebuildSchedulerImmediateTests>()
        );
    }
}
