using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewRebuildSchedulerTests {
    private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BusyRecheck = TimeSpan.FromSeconds(3);

    private FakeTimeProvider time = null!;
    private DateTimeOffset startTime;
    private ListLogger<WebViewRebuildSchedulerTests> logger = null!;
    private List<IReadOnlyList<string>> rebuilds = null!;
    private List<TimeSpan> rebuildTimes = null!;
    private Func<bool> isBusy = null!;
    private Func<bool> canRebuild = null!;
    private Func<IReadOnlyList<string>, Task> rebuild = null!;
    private Action<Action> post = null!;
    private WebViewRebuildScheduler sut = null!;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        startTime = time.GetUtcNow();
        logger = new ListLogger<WebViewRebuildSchedulerTests>();
        rebuilds = [];
        rebuildTimes = [];
        isBusy = () => false;
        canRebuild = () => true;
        rebuild = reasons => {
            lock (rebuilds) {
                rebuilds.Add(reasons);
                rebuildTimes.Add(time.GetUtcNow() - startTime);
            }

            return Task.CompletedTask;
        };
        post = action => action();
        sut = CreateSut();
    }

    [TearDown]
    public void TearDown() {
        sut.Stop();
    }

    [Test]
    public void Trigger_ThreeTriggersWithinDebounce_RebuildsOnceAfterLastDebounceWithAllReasons() {
        sut.Trigger("a");
        time.Advance(TimeSpan.FromSeconds(1));
        sut.Trigger("b");
        time.Advance(TimeSpan.FromSeconds(1));
        sut.Trigger("c");

        time.Advance(TimeSpan.FromSeconds(2.9));
        int countBefore = rebuilds.Count;
        time.Advance(TimeSpan.FromSeconds(0.1));

        using (Assert.EnterMultipleScope()) {
            Assert.That(countBefore, Is.EqualTo(0));
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { "a", "b", "c" }));
        }
    }

    [Test]
    public void Trigger_SameReasonRepeated_KeepsReasonOnce() {
        sut.Trigger("a");
        sut.Trigger("a");

        time.Advance(Debounce);

        Assert.That(rebuilds[0], Is.EqualTo(new[] { "a" }));
    }

    [Test]
    public void Trigger_BusyUntilTenSeconds_RebuildsAtTwelveSecondsWithBusyRecheck() {
        isBusy = () => time.GetUtcNow() - startTime < TimeSpan.FromSeconds(10);
        sut = CreateSut();

        sut.Trigger("a");
        for (int second = 0; second < 11; second++) {
            time.Advance(TimeSpan.FromSeconds(1));
        }

        int countAtEleven = rebuilds.Count;
        time.Advance(TimeSpan.FromSeconds(1));

        using (Assert.EnterMultipleScope()) {
            Assert.That(countAtEleven, Is.EqualTo(0));
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuildTimes[0], Is.EqualTo(TimeSpan.FromSeconds(12)));
        }
    }

    [Test]
    public void Trigger_SkipDelayAndNotBusy_RebuildsImmediately() {
        sut.Trigger("now", skipDelay: true);

        Assert.That(rebuilds, Has.Count.EqualTo(1));
    }

    [Test]
    public void Trigger_SkipDelayWhileBusy_StillDefersUntilNotBusy() {
        bool busy = true;
        isBusy = () => busy;
        sut = CreateSut();

        sut.Trigger("now", skipDelay: true);
        int countWhileBusy = rebuilds.Count;
        busy = false;
        time.Advance(BusyRecheck);

        using (Assert.EnterMultipleScope()) {
            Assert.That(countWhileBusy, Is.EqualTo(0));
            Assert.That(rebuilds, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void Trigger_WhileRebuilding_RebuildsAgainOnceAfterDebounceAndNeverConcurrently() {
        // 不使用 RunContinuationsAsynchronously，使排程器的延續在 SetResult 內同步完成，之後的斷言不需要等待其他執行緒。
        TaskCompletionSource firstRebuild = new();
        int running = 0;
        int maxRunning = 0;
        int calls = 0;
        rebuild = reasons => {
            int current = Interlocked.Increment(ref running);
            maxRunning = Math.Max(maxRunning, current);
            bool isFirst = Interlocked.Increment(ref calls) == 1;
            lock (rebuilds) {
                rebuilds.Add(reasons);
            }

            if (isFirst) {
                return WaitForFirstAsync();
            }

            Interlocked.Decrement(ref running);
            return Task.CompletedTask;
        };
        sut = CreateSut();
        sut.Trigger("first");
        time.Advance(Debounce);

        async Task WaitForFirstAsync() {
            await firstRebuild.Task;
            Interlocked.Decrement(ref running);
        }

        sut.Trigger("second");
        sut.Trigger("third");
        time.Advance(TimeSpan.FromSeconds(10));
        int countWhileRunning = rebuilds.Count;
        firstRebuild.SetResult();
        time.Advance(TimeSpan.FromSeconds(2.9));
        int countBeforeDebounce = rebuilds.Count;
        time.Advance(TimeSpan.FromSeconds(0.1));

        using (Assert.EnterMultipleScope()) {
            Assert.That(countWhileRunning, Is.EqualTo(1));
            Assert.That(countBeforeDebounce, Is.EqualTo(1));
            Assert.That(rebuilds, Has.Count.EqualTo(2));
            Assert.That(rebuilds[1], Is.EqualTo(new[] { "second", "third" }));
            Assert.That(maxRunning, Is.EqualTo(1));
        }
    }

    [Test]
    public void Trigger_BeforeDebounceElapsed_DoesNotRebuild() {
        sut.Trigger("a");

        time.Advance(TimeSpan.FromSeconds(2.9));

        Assert.That(rebuilds, Is.Empty);
    }

    [Test]
    public void Trigger_CannotRebuild_DiscardsWithoutRebuildOrException() {
        canRebuild = () => false;
        sut = CreateSut();
        sut.Trigger("a");

        Assert.DoesNotThrow(() => time.Advance(Debounce));

        Assert.That(rebuilds, Is.Empty);
    }

    [Test]
    public void Trigger_AfterStop_DoesNothing() {
        sut.Trigger("a");
        sut.Stop();

        time.Advance(TimeSpan.FromSeconds(10));
        sut.Trigger("b");
        time.Advance(TimeSpan.FromSeconds(10));

        Assert.That(rebuilds, Is.Empty);
    }

    [Test]
    public void Trigger_RebuildThrows_LogsOneErrorAndLaterTriggersStillRebuild() {
        int calls = 0;
        rebuild = reasons => {
            calls++;
            if (calls == 1) {
                throw new InvalidOperationException("boom");
            }

            lock (rebuilds) {
                rebuilds.Add(reasons);
            }

            return Task.CompletedTask;
        };
        sut = CreateSut();

        sut.Trigger("a");
        time.Advance(Debounce);
        sut.Trigger("b");
        time.Advance(Debounce);

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Error)[0].Exception, Is.InstanceOf<InvalidOperationException>());
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { "b" }));
        }
    }

    [Test]
    public void Trigger_IsBusyThrows_TreatsAsNotBusyAndLogsOneWarning() {
        isBusy = () => throw new InvalidOperationException("busy");
        sut = CreateSut();

        sut.Trigger("a");
        time.Advance(Debounce);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Warning), Has.Count.EqualTo(1));
        }
    }

    [Test]
    public void Trigger_TenThreadsConcurrently_ProducesOneRebuild() {
        Parallel.For(0, 10, index => sut.Trigger("r" + index));

        time.Advance(Debounce);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Has.Count.EqualTo(10));
        }
    }

    [Test]
    public void Trigger_DueNotificationRunsAfterAnotherTrigger_WaitsForRemainingDebounce() {
        Queue<Action> queued = [];
        post = queued.Enqueue;
        sut = CreateSut();
        sut.Trigger("a");
        time.Advance(Debounce);
        sut.Trigger("b");

        while (queued.Count > 0) {
            queued.Dequeue()();
        }

        int countBeforeLastDebounce = rebuilds.Count;
        time.Advance(Debounce);
        while (queued.Count > 0) {
            queued.Dequeue()();
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(countBeforeLastDebounce, Is.EqualTo(0));
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { "a", "b" }));
        }
    }

    [Test]
    public void Trigger_NewTriggerArrivesDuringBusyCheck_IsNotConsumedBeforeItsOwnDebounce() {
        bool triggered = false;
        isBusy = () => {
            if (!triggered) {
                triggered = true;
                sut.Trigger("b");
            }

            return false;
        };
        sut = CreateSut();
        sut.Trigger("a");

        time.Advance(Debounce);
        int countAfterFirstDue = rebuilds.Count;
        time.Advance(TimeSpan.FromSeconds(2.9));
        int countBeforeSecondDeadline = rebuilds.Count;
        time.Advance(TimeSpan.FromSeconds(0.1));

        using (Assert.EnterMultipleScope()) {
            Assert.That(countAfterFirstDue, Is.EqualTo(0));
            Assert.That(countBeforeSecondDeadline, Is.EqualTo(0));
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { "a", "b" }));
        }
    }

    [Test]
    public void Trigger_NewTriggerArrivesDuringCanRebuildCheck_IsNotConsumedBeforeItsOwnDebounce() {
        bool triggered = false;
        canRebuild = () => {
            if (!triggered) {
                triggered = true;
                sut.Trigger("b");
            }

            return true;
        };
        sut = CreateSut();
        sut.Trigger("a");

        time.Advance(Debounce);
        int countAfterFirstDue = rebuilds.Count;
        time.Advance(Debounce);

        using (Assert.EnterMultipleScope()) {
            Assert.That(countAfterFirstDue, Is.EqualTo(0));
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { "a", "b" }));
        }
    }

    [Test]
    public void Trigger_NewTriggerArrivesDuringCanRebuildCheckThatReturnsFalse_KeepsNewTriggerForItsOwnDue() {
        int canRebuildCalls = 0;
        canRebuild = () => {
            canRebuildCalls++;
            if (canRebuildCalls == 1) {
                sut.Trigger("b");
                return false;
            }

            return true;
        };
        sut = CreateSut();
        sut.Trigger("a");

        time.Advance(Debounce);
        time.Advance(Debounce);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { "a", "b" }));
        }
    }

    [Test]
    public async Task Trigger_NewTriggerArrivesWhileBusyRecheckIsArmed_RebuildsAtNewDebounceDeadlineAsync() {
        TimeSpan busyRecheck = TimeSpan.FromSeconds(10);
        HookingTimeProvider hooking = new();
        DateTimeOffset start = hooking.GetUtcNow();
        List<TimeSpan> rebuildTimes = [];
        List<IReadOnlyList<string>> rebuildReasons = [];
        int busyChecks = 0;
        WebViewRebuildScheduler scheduler = new(
            hooking,
            Debounce,
            busyRecheck,
            () => ++busyChecks == 1,
            () => true,
            reasons => {
                rebuildReasons.Add(reasons);
                rebuildTimes.Add(hooking.GetUtcNow() - start);
                return Task.CompletedTask;
            },
            action => action(),
            logger
        );
        Task? concurrentTrigger = null;

        // 忙碌重查的計時器即將排程時，另一個執行緒送入新觸發。新觸發的防抖期限（第 6 秒）早於忙碌重查（第 13 秒），
        // 重建必須發生在新的防抖期限，不能被忙碌重查的計時器蓋成第 13 秒。
        hooking.BeforeChange = delay => {
            if (delay != busyRecheck || concurrentTrigger is not null) {
                return;
            }

            concurrentTrigger = Task.Run(() => scheduler.Trigger("b"));

            // 排程器若在鎖內排程，新觸發會等到忙碌重查排程完成才進入，此處只給有限的時間，不等待它。
            concurrentTrigger.Wait(TimeSpan.FromMilliseconds(500));
        };

        scheduler.Trigger("a");
        hooking.Advance(Debounce);
        TimeSpan firstDue = hooking.GetUtcNow() - start;
        await concurrentTrigger!;
        hooking.BeforeChange = null;
        hooking.Advance(Debounce);
        scheduler.Stop();

        using (Assert.EnterMultipleScope()) {
            Assert.That(firstDue, Is.EqualTo(Debounce));
            Assert.That(rebuildTimes, Is.EqualTo(new[] { TimeSpan.FromSeconds(6) }));
            Assert.That(rebuildReasons[0], Is.EqualTo(new[] { "a", "b" }));
        }
    }

    [Test]
    public void Trigger_PostThrows_DoesNotThrowAndLogsError() {
        post = _ => throw new InvalidOperationException("dispatcher closed");
        sut = CreateSut();
        sut.Trigger("a");

        Assert.DoesNotThrow(() => time.Advance(Debounce));

        Assert.That(logger.Of(LogLevel.Error), Has.Count.EqualTo(1));
    }

    [TestCase("")]
    [TestCase(" ")]
    public void Trigger_BlankReason_ThrowsArgumentException(string reason) {
        Assert.Throws<ArgumentException>(() => sut.Trigger(reason));
    }

    private WebViewRebuildScheduler CreateSut() {
        return new WebViewRebuildScheduler(
            time,
            Debounce,
            BusyRecheck,
            () => isBusy(),
            () => canRebuild(),
            reasons => rebuild(reasons),
            action => post(action),
            logger
        );
    }

    private sealed class HookingTimeProvider : TimeProvider {
        private readonly FakeTimeProvider inner = new();

        public Action<TimeSpan>? BeforeChange { get; set; }

        public override long TimestampFrequency => inner.TimestampFrequency;

        public override DateTimeOffset GetUtcNow() {
            return inner.GetUtcNow();
        }

        public override long GetTimestamp() {
            return inner.GetTimestamp();
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) {
            return new HookingTimer(inner.CreateTimer(callback, state, dueTime, period), this);
        }

        public void Advance(TimeSpan delta) {
            inner.Advance(delta);
        }

        private sealed class HookingTimer : ITimer {
            private readonly ITimer timer;
            private readonly HookingTimeProvider owner;

            public HookingTimer(ITimer timer, HookingTimeProvider owner) {
                this.timer = timer;
                this.owner = owner;
            }

            public bool Change(TimeSpan dueTime, TimeSpan period) {
                owner.BeforeChange?.Invoke(dueTime);
                return timer.Change(dueTime, period);
            }

            public void Dispose() {
                timer.Dispose();
            }

            public ValueTask DisposeAsync() {
                return timer.DisposeAsync();
            }
        }
    }
}
