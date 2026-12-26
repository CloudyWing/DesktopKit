using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewRebuildSchedulerDisplayChangeTests {
    private const string DisplayReason = nameof(RecoveryTriggers.DisplaySettingsChanged);
    private static readonly TimeSpan Debounce = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BusyRecheck = TimeSpan.FromSeconds(3);
    private static readonly DisplayMonitor Primary = new(0, 0, 1920, 1080, 96, 96);
    private static readonly DisplayConfiguration OneMonitor = new([Primary]);
    private static readonly DisplayConfiguration ThreeMonitors = new([
        Primary,
        new DisplayMonitor(1920, 0, 3840, 1080, 96, 96),
        new DisplayMonitor(-1920, 0, 0, 1080, 144, 144)
    ]);

    private FakeTimeProvider time = null!;
    private DateTimeOffset startTime;
    private ListLogger<WebViewRebuildSchedulerDisplayChangeTests> logger = null!;
    private List<IReadOnlyList<string>> rebuilds = null!;
    private List<double> rebuildSeconds = null!;
    private Func<DisplayConfiguration?> readConfiguration = null!;
    private Func<bool> isControlVisible = null!;
    private Func<bool?> readFrontBuffer = null!;
    private Func<bool> isBusy = null!;
    private DisplayChangeEvaluator evaluator = null!;
    private int evaluations;
    private int skipped;
    private WebViewRebuildScheduler sut = null!;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        startTime = time.GetUtcNow();
        logger = new ListLogger<WebViewRebuildSchedulerDisplayChangeTests>();
        rebuilds = [];
        rebuildSeconds = [];
        readConfiguration = () => ThreeMonitors;
        isControlVisible = () => true;
        readFrontBuffer = () => true;
        isBusy = () => false;
        evaluations = 0;
        skipped = 0;
        evaluator = new DisplayChangeEvaluator(
            () => readConfiguration(),
            () => isControlVisible(),
            () => readFrontBuffer()
        );
        evaluator.CaptureBaseline();
        sut = CreateSut(reasons => {
            rebuilds.Add(reasons);
            rebuildSeconds.Add((time.GetUtcNow() - startTime).TotalSeconds);
            evaluator.CaptureBaseline();
            return Task.CompletedTask;
        });
    }

    [TearDown]
    public void TearDown() {
        sut.Stop();
    }

    [TestCase(true, 0)]
    [TestCase(false, 1)]
    public void Trigger_MeasuredWakeSequence_RebuildsOnlyWhenBufferUnavailable(bool isAvailable, int expected) {
        readFrontBuffer = () => isAvailable;
        ReadOneMonitorUntil(TimeSpan.FromSeconds(3.1));

        TriggerDisplayChange();
        AdvanceTo(3.1);
        TriggerDisplayChange();
        AdvanceTo(4.6);
        TriggerDisplayChange();
        AdvanceTo(30);

        Assert.That(rebuilds, Has.Count.EqualTo(expected));
    }

    [TestCase(3.1, true, 0)]
    [TestCase(3.1, false, 1)]
    [TestCase(4.5, true, 0)]
    [TestCase(4.5, false, 1)]
    [TestCase(4.6, true, 0)]
    [TestCase(4.6, false, 1)]
    public void Trigger_MonitorsReturnAfterInterval_RebuildsOnlyWhenBufferUnavailable(
        double interval,
        bool isAvailable,
        int expected
    ) {
        readFrontBuffer = () => isAvailable;
        ReadOneMonitorUntil(TimeSpan.FromSeconds(interval));

        TriggerDisplayChange();
        AdvanceTo(interval);
        TriggerDisplayChange();
        AdvanceTo(30);

        Assert.That(rebuilds, Has.Count.EqualTo(expected));
    }

    [Test]
    public void Trigger_ConfigurationStaysDifferent_RebuildsOnceTenSecondsAfterLastTrigger() {
        readConfiguration = () => OneMonitor;
        TriggerDisplayChange();
        AdvanceTo(2);
        TriggerDisplayChange();

        AdvanceTo(11.9);
        int countBefore = rebuilds.Count;
        AdvanceTo(40);

        using (Assert.EnterMultipleScope()) {
            Assert.That(countBefore, Is.EqualTo(0));
            Assert.That(rebuildSeconds, Is.EqualTo(new[] { 12d }).Within(0.001));
        }
    }

    [Test]
    public void Trigger_MonitorsReturnWithoutNewTrigger_SkipsAfterSettleDelay() {
        ReadOneMonitorUntil(TimeSpan.FromSeconds(5));

        TriggerDisplayChange();
        AdvanceTo(9.9);
        int skippedBefore = skipped;
        AdvanceTo(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(skippedBefore, Is.EqualTo(0));
            Assert.That(skipped, Is.EqualTo(1));
            Assert.That(evaluations, Is.EqualTo(2));
            Assert.That(rebuilds, Is.Empty);
        }
    }

    [Test]
    public void Trigger_DisplayChangeWhileWaitingForSettle_RestartsSettleDelay() {
        readFrontBuffer = () => false;
        ReadOneMonitorUntil(TimeSpan.FromSeconds(4));
        TriggerDisplayChange();
        AdvanceTo(4);

        TriggerDisplayChange();
        AdvanceTo(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(evaluations, Is.EqualTo(3));
            Assert.That(rebuildSeconds, Is.EqualTo(new[] { 14d }).Within(0.001));
        }
    }

    [Test]
    public void Trigger_SameConfigurationAndAvailableBuffer_SkipsOnceAndClearsPending() {
        TriggerDisplayChange();
        AdvanceTo(3);
        sut.Trigger("later");
        AdvanceTo(6);

        using (Assert.EnterMultipleScope()) {
            Assert.That(skipped, Is.EqualTo(1));
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { "later" }));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Trigger_MergedWithOtherSource_RebuildsAfterDebounceWithoutEvaluating(bool isDisplayFirst) {
        if (isDisplayFirst) {
            TriggerDisplayChange();
            sut.Trigger("other");
        } else {
            sut.Trigger("other");
            TriggerDisplayChange();
        }

        AdvanceTo(3);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuildSeconds, Is.EqualTo(new[] { 3d }).Within(0.001));
            Assert.That(evaluations, Is.EqualTo(0));
        }
    }

    [Test]
    public void Trigger_RequestRebuildWithDisplayReason_RebuildsWithoutEvaluating() {
        sut.Trigger(DisplayReason);

        AdvanceTo(3);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(evaluations, Is.EqualTo(0));
        }
    }

    [Test]
    public void Trigger_RequestRebuildWithPendingDisplayReason_RebuildsWithoutEvaluating() {
        TriggerDisplayChange();

        sut.Trigger(DisplayReason);
        AdvanceTo(3);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(evaluations, Is.EqualTo(0));
        }
    }

    [Test]
    public void Trigger_SkipDelayAfterDisplayChange_RebuildsImmediatelyWithoutEvaluating() {
        TriggerDisplayChange();

        sut.Trigger("now", skipDelay: true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(evaluations, Is.EqualTo(0));
        }
    }

    [Test]
    public void Trigger_OtherSourceWhileWaitingForSettle_RebuildsAfterItsOwnDebounce() {
        readConfiguration = () => OneMonitor;
        TriggerDisplayChange();
        AdvanceTo(4);

        sut.Trigger("other");
        AdvanceTo(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuildSeconds, Is.EqualTo(new[] { 7d }).Within(0.001));
            Assert.That(evaluations, Is.EqualTo(1));
        }
    }

    [Test]
    public void Trigger_ConfigurationUnreadable_RebuildsAfterDebounce() {
        readConfiguration = () => null;

        TriggerDisplayChange();
        AdvanceTo(3);

        Assert.That(rebuilds, Has.Count.EqualTo(1));
    }

    [Test]
    public void Trigger_BaselineUnreadable_RebuildsAfterDebounce() {
        readConfiguration = () => throw new InvalidOperationException("display");
        evaluator.CaptureBaseline();
        readConfiguration = () => ThreeMonitors;

        TriggerDisplayChange();
        AdvanceTo(3);

        Assert.That(rebuilds, Has.Count.EqualTo(1));
    }

    [TestCase(null)]
    [TestCase(false)]
    public void Trigger_BufferUnreadableOrUnavailable_RebuildsOnceAfterSettleDelay(bool? buffer) {
        readFrontBuffer = () => buffer;

        TriggerDisplayChange();
        AdvanceTo(30);

        Assert.That(rebuildSeconds, Is.EqualTo(new[] { 10d }).Within(0.001));
    }

    [Test]
    public void Trigger_ControlInvisible_RebuildsOnceAfterSettleDelay() {
        isControlVisible = () => false;

        TriggerDisplayChange();
        AdvanceTo(30);

        Assert.That(rebuildSeconds, Is.EqualTo(new[] { 10d }).Within(0.001));
    }

    [Test]
    public void Trigger_BufferRecoversWhileWaitingForSettle_SkipsRebuild() {
        readFrontBuffer = () => time.GetUtcNow() - startTime >= TimeSpan.FromSeconds(5);

        TriggerDisplayChange();
        AdvanceTo(9.9);
        int skippedBefore = skipped;
        AdvanceTo(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(skippedBefore, Is.EqualTo(0));
            Assert.That(skipped, Is.EqualTo(1));
            Assert.That(rebuilds, Is.Empty);
        }
    }

    [Test]
    public void Trigger_EvaluationThrows_RebuildsAndLogsWarning() {
        readFrontBuffer = () => throw new InvalidOperationException("buffer");

        TriggerDisplayChange();
        AdvanceTo(3);

        using (Assert.EnterMultipleScope()) {
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4119), Is.EqualTo(1));
        }
    }

    [Test]
    public void Trigger_Busy_EvaluatesOnlyAfterBusyEnds() {
        bool busy = true;
        isBusy = () => busy;

        TriggerDisplayChange();
        AdvanceTo(9);
        int evaluationsWhileBusy = evaluations;
        busy = false;
        AdvanceTo(12);

        using (Assert.EnterMultipleScope()) {
            Assert.That(evaluationsWhileBusy, Is.EqualTo(0));
            Assert.That(evaluations, Is.EqualTo(1));
            Assert.That(skipped, Is.EqualTo(1));
            Assert.That(rebuilds, Is.Empty);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Trigger_NewTriggerDuringEvaluation_IsNotConsumed(bool isFirstPresentable) {
        bool triggered = false;
        readFrontBuffer = () => {
            if (triggered) {
                return true;
            }

            triggered = true;
            sut.Trigger("other");
            return isFirstPresentable;
        };
        TriggerDisplayChange();

        AdvanceTo(3);
        int countAfterFirstDue = rebuilds.Count;
        AdvanceTo(6);

        using (Assert.EnterMultipleScope()) {
            Assert.That(countAfterFirstDue, Is.EqualTo(0));
            Assert.That(skipped, Is.EqualTo(0));
            Assert.That(rebuilds, Has.Count.EqualTo(1));
            Assert.That(rebuilds[0], Is.EqualTo(new[] { DisplayReason, "other" }));
        }
    }

    [TestCase(false, 0)]
    [TestCase(true, 1)]
    public void Trigger_DuringRebuild_RebuildsAgainOnlyForOtherSource(bool hasOtherSource, int expectedExtra) {
        TaskCompletionSource firstRebuild = new();
        int calls = 0;
        sut.Stop();
        sut = CreateSut(_ => {
            // 第一次重建建立的 WebView 以重建當下的配置作為新基準。
            evaluator.CaptureBaseline();
            return ++calls == 1 ? firstRebuild.Task : Task.CompletedTask;
        });
        readConfiguration = () => OneMonitor;
        sut.Trigger("first", skipDelay: true);

        TriggerDisplayChange();
        if (hasOtherSource) {
            sut.Trigger("second");
        }

        firstRebuild.SetResult();
        AdvanceTo(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(calls, Is.EqualTo(1 + expectedExtra));
            Assert.That(skipped, Is.EqualTo(1 - expectedExtra));
        }
    }

    [Test]
    public void Trigger_AnySource_LogsReceptionAtDebug() {
        sut.Trigger("manual");
        TriggerDisplayChange();

        Assert.That(logger.Entries.Count(entry => entry.EventId.Id == 4106), Is.EqualTo(2));
    }

    private void TriggerDisplayChange() {
        sut.Trigger(DisplayReason, false, true);
    }

    private void ReadOneMonitorUntil(TimeSpan restoredAt) {
        readConfiguration = () => time.GetUtcNow() - startTime < restoredAt ? OneMonitor : ThreeMonitors;
    }

    // FakeTimeProvider 的單次推進以推進後的時間執行回呼，分成小步才能量到實際的到期時間。
    private void AdvanceTo(double seconds) {
        DateTimeOffset target = startTime + TimeSpan.FromSeconds(seconds);
        while (time.GetUtcNow() < target) {
            TimeSpan remaining = target - time.GetUtcNow();
            TimeSpan step = TimeSpan.FromMilliseconds(100);
            time.Advance(remaining < step ? remaining : step);
        }
    }

    private WebViewRebuildScheduler CreateSut(Func<IReadOnlyList<string>, Task> rebuild) {
        return new WebViewRebuildScheduler(
            time,
            Debounce,
            BusyRecheck,
            () => isBusy(),
            () => true,
            rebuild,
            action => action(),
            logger,
            () => {
                evaluations++;
                return evaluator.Evaluate();
            },
            () => skipped++
        );
    }
}
