using CloudyWing.DesktopKit.Wpf.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class FrameLossMonitorTests {
    private const int RedrawEventId = 4921;
    private const int ExhaustedEventId = 4922;
    private const int DisabledEventId = 4923;
    private const int FailedEventId = 4924;

    private FakeTimeProvider time = null!;
    private FakeFrameSource source = null!;
    private RecordingLogger logger = null!;
    private Queue<Action> posted = null!;
    private int postCount;

    [SetUp]
    public void SetUp() {
        time = new FakeTimeProvider();
        source = new FakeFrameSource();
        logger = new RecordingLogger();
        posted = new Queue<Action>();
        postCount = 0;
    }

    [Test]
    public void Check_FrameArrivedAfterLastAccepted_RedrawsOnceAndStops() {
        using FrameLossMonitor sut = CreateSut();
        source.OnRedraw = source.PresentFrame;
        source.PresentFrame();
        source.DropFrame();

        Advance(TimeSpan.FromMilliseconds(99));
        int beforeSettle = source.RedrawCount;
        Advance(TimeSpan.FromSeconds(5));

        using (Assert.EnterMultipleScope()) {
            Assert.That(beforeSettle, Is.Zero);
            Assert.That(source.RedrawCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Check_LossFoundByConfirmation_RedrawsAfterSettle() {
        using FrameLossMonitor sut = CreateSut();
        source.PresentFrame();
        Advance(TimeSpan.FromMilliseconds(100));
        source.DropFrame();

        Advance(TimeSpan.FromMilliseconds(399));
        int before = source.RedrawCount;
        Advance(TimeSpan.FromMilliseconds(1));

        using (Assert.EnterMultipleScope()) {
            Assert.That(before, Is.Zero);
            Assert.That(source.RedrawCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Check_AllFramesPresented_NeverRedrawsAndBecomesIdle() {
        using FrameLossMonitor sut = CreateSut();
        source.PresentFrame();
        Advance(TimeSpan.FromSeconds(1));
        int timers = postCount;
        int reads = source.ArrivedReads;
        int probes = source.ProbeCount;

        Advance(TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(1));

        using (Assert.EnterMultipleScope()) {
            Assert.That(source.RedrawCount, Is.Zero);
            Assert.That(postCount, Is.EqualTo(timers));
            Assert.That(source.ArrivedReads, Is.EqualTo(reads));
            Assert.That(source.ProbeCount, Is.EqualTo(probes));
        }
    }

    [Test]
    public void Check_FrameProducedByRedraw_DoesNotRedrawAgain() {
        using FrameLossMonitor sut = CreateSut();
        source.OnRedraw = source.PresentFrame;
        source.DropFrame();

        Advance(TimeSpan.FromSeconds(30));

        Assert.That(source.RedrawCount, Is.EqualTo(1));
    }

    [Test]
    public void Check_RedrawLostAgain_RetriesByIntervalThenStops() {
        using FrameLossMonitor sut = CreateSut();
        int attempts = 0;
        source.OnRedraw = () => {
            if (++attempts < 3) {
                source.DropFrame();
            } else {
                source.PresentFrame();
            }
        };
        source.DropFrame();

        Advance(TimeSpan.FromMilliseconds(100));
        int first = source.RedrawCount;
        Advance(TimeSpan.FromMilliseconds(100));
        int second = source.RedrawCount;
        Advance(TimeSpan.FromMilliseconds(200));
        int third = source.RedrawCount;
        Advance(TimeSpan.FromSeconds(30));

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.EqualTo(1));
            Assert.That(second, Is.EqualTo(2));
            Assert.That(third, Is.EqualTo(3));
            Assert.That(source.RedrawCount, Is.EqualTo(3));
        }
    }

    [Test]
    public void Check_LockUnavailable_RedrawsOnlyAfterLockReturns() {
        using FrameLossMonitor sut = CreateSut();
        source.CanLock = false;
        source.OnRedraw = source.PresentFrame;
        source.DropFrame();
        Advance(TimeSpan.FromMilliseconds(700));
        int whileUnavailable = source.RedrawCount;

        source.CanLock = true;
        Advance(TimeSpan.FromSeconds(5));

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileUnavailable, Is.Zero);
            Assert.That(source.RedrawCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Recheck_AfterBecomingPresentable_Redraws() {
        using FrameLossMonitor sut = CreateSut();
        source.IsPresentable = false;
        source.OnRedraw = source.PresentFrame;
        source.DropFrame();
        Advance(TimeSpan.FromSeconds(10));
        int whileHidden = source.RedrawCount;
        int idleTimers = postCount;

        source.IsPresentable = true;
        sut.Recheck();
        Advance(TimeSpan.FromSeconds(5));

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileHidden, Is.Zero);
            Assert.That(idleTimers, Is.EqualTo(1));
            Assert.That(source.RedrawCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void ContentChanged_Unconfirmed_RedrawsEvenWhenCountsMatched() {
        using FrameLossMonitor sut = CreateSut();
        source.PresentFrame();
        Advance(TimeSpan.FromSeconds(2));
        source.OnRedraw = source.PresentFrame;

        source.RaiseContentChanged(false);
        Advance(TimeSpan.FromSeconds(2));

        Assert.That(source.RedrawCount, Is.EqualTo(1));
    }

    [Test]
    public void Check_FramesKeepArriving_DoesNotRedrawOrRestartTimerPerFrame() {
        using FrameLossMonitor sut = CreateSut();

        for (int i = 0; i < 200; i++) {
            source.PresentFrame();
            Advance(TimeSpan.FromMilliseconds(16));
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(source.RedrawCount, Is.Zero);
            // 3.2 秒內約每 100 毫秒檢查一次；逐格重設時計時器不會到期。
            Assert.That(postCount, Is.InRange(25, 40));
        }
    }

    [Test]
    public void Check_EightRetriesFail_StopsAndLogsOnce() {
        using FrameLossMonitor sut = CreateSut();
        source.DropFrame();

        Advance(TimeSpan.FromSeconds(60));
        int redraws = source.RedrawCount;
        int timers = postCount;
        sut.Recheck();
        Advance(TimeSpan.FromSeconds(60));

        using (Assert.EnterMultipleScope()) {
            Assert.That(redraws, Is.EqualTo(8));
            Assert.That(timers, Is.EqualTo(9));
            Assert.That(source.RedrawCount, Is.EqualTo(16));
            Assert.That(logger.Count(ExhaustedEventId), Is.EqualTo(1));
        }
    }

    [Test]
    public void Check_ThreeConsecutiveExhaustions_Disables() {
        using FrameLossMonitor sut = CreateSut();
        source.DropFrame();

        for (int i = 0; i < 4; i++) {
            sut.Recheck();
            Advance(TimeSpan.FromSeconds(60));
        }

        using (Assert.EnterMultipleScope()) {
            Assert.That(source.RedrawCount, Is.EqualTo(24));
            Assert.That(logger.Count(DisabledEventId), Is.EqualTo(1));
            Assert.That(source.IsDisposed, Is.True);
        }
    }

    [Test]
    public void Check_ExhaustedOnlyByUnavailableLock_DoesNotDisable() {
        using FrameLossMonitor sut = CreateSut();
        source.CanLock = false;
        source.DropFrame();

        for (int i = 0; i < 5; i++) {
            sut.Recheck();
            Advance(TimeSpan.FromSeconds(60));
        }

        source.CanLock = true;
        source.OnRedraw = source.PresentFrame;
        sut.Recheck();
        Advance(TimeSpan.FromSeconds(5));

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Count(DisabledEventId), Is.Zero);
            Assert.That(source.RedrawCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Dispose_CallbackAlreadyPosted_DoesNotReadSource() {
        FrameLossMonitor sut = CreateSut();
        source.DropFrame();
        time.Advance(TimeSpan.FromMilliseconds(100));
        Assume.That(posted, Has.Count.EqualTo(1));

        sut.Dispose();
        Drain();

        using (Assert.EnterMultipleScope()) {
            Assert.That(source.ReadsAfterDispose, Is.Zero);
            Assert.That(source.ProbeCount, Is.Zero);
            Assert.That(source.ArrivedReads, Is.Zero);
            Assert.That(source.IsDisposed, Is.True);
            Assert.That(source.HasSubscriber, Is.False);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Check_SourceThrows_DisablesWithoutPropagating(bool isProbeThrowing) {
        using FrameLossMonitor sut = CreateSut();
        InvalidOperationException failure = new("disposed");
        if (isProbeThrowing) {
            source.ProbeException = failure;
        } else {
            source.OnRedraw = () => throw failure;
        }

        source.DropFrame();

        using (Assert.EnterMultipleScope()) {
            Assert.DoesNotThrow(() => Advance(TimeSpan.FromSeconds(5)));
            Assert.That(logger.Count(FailedEventId), Is.EqualTo(1));
            Assert.That(source.IsDisposed, Is.True);
        }
    }

    [Test]
    public void ContentChanged_SourceThrows_DoesNotPropagate() {
        using FrameLossMonitor sut = CreateSut();
        source.ArrivedException = new InvalidOperationException("disposed");

        using (Assert.EnterMultipleScope()) {
            Assert.DoesNotThrow(() => source.RaiseContentChanged(true));
            Assert.That(logger.Count(FailedEventId), Is.EqualTo(1));
        }
    }

    [Test]
    public void ContentChanged_Handler_OnlyRecordsAndSchedules() {
        using FrameLossMonitor sut = CreateSut();

        source.PresentFrame();

        using (Assert.EnterMultipleScope()) {
            Assert.That(source.ProbeCount, Is.Zero);
            Assert.That(source.RedrawCount, Is.Zero);
            Assert.That(logger.Count(RedrawEventId), Is.Zero);
        }
    }

    private FrameLossMonitor CreateSut() {
        return new FrameLossMonitor(source, time, action => {
            postCount++;
            posted.Enqueue(action);
        }, logger);
    }

    private void Advance(TimeSpan duration) {
        Advance(duration, TimeSpan.FromMilliseconds(1));
    }

    private void Advance(TimeSpan duration, TimeSpan step) {
        for (TimeSpan elapsed = TimeSpan.Zero; elapsed < duration; elapsed += step) {
            time.Advance(step);
            Drain();
        }
    }

    private void Drain() {
        while (posted.TryDequeue(out Action? action)) {
            action();
        }
    }

    private sealed class FakeFrameSource : IFrameSource {
        private long arrived;
        private bool isPresentable = true;

        public event Action<bool>? ContentChanged;

        public Action? OnRedraw { get; set; }

        public bool CanLock { get; set; } = true;

        public Exception? ProbeException { get; set; }

        public Exception? ArrivedException { get; set; }

        public int RedrawCount { get; private set; }

        public int ProbeCount { get; private set; }

        public int ArrivedReads { get; private set; }

        public int ReadsAfterDispose { get; private set; }

        public bool IsDisposed { get; private set; }

        public bool HasSubscriber => ContentChanged is not null;

        public long ArrivedCount {
            get {
                Track();
                ArrivedReads++;
                return ArrivedException is null ? arrived : throw ArrivedException;
            }
        }

        public bool IsPresentable {
            get {
                Track();
                return isPresentable;
            }
            set => isPresentable = value;
        }

        public void PresentFrame() {
            arrived++;
            RaiseContentChanged(true);
        }

        public void DropFrame() {
            arrived++;
        }

        public void RaiseContentChanged(bool isAccepted) {
            ContentChanged?.Invoke(isAccepted);
        }

        public bool TryProbeLock() {
            Track();
            ProbeCount++;
            return ProbeException is null ? CanLock : throw ProbeException;
        }

        public void RequestRedraw() {
            Track();
            RedrawCount++;
            OnRedraw?.Invoke();
        }

        public void Dispose() {
            IsDisposed = true;
        }

        private void Track() {
            if (IsDisposed) {
                ReadsAfterDispose++;
            }
        }
    }

    private sealed class RecordingLogger : ILogger {
        private readonly List<int> eventIds = [];

        public int Count(int eventId) => eventIds.Count(id => id == eventId);

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) {
            eventIds.Add(eventId.Id);
        }
    }
}
