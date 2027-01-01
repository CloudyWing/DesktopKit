using System.Windows.Threading;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Wpf.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Recovery;

[TestFixture]
public sealed class WebViewRebuildWatchTests {
    private SignalingTimeProvider time = null!;
    private ListLogger<WebViewRebuildWatchTests> logger = null!;
    private long tickCount;
    private int probeCount;

    [SetUp]
    public void SetUp() {
        time = new SignalingTimeProvider();
        logger = new ListLogger<WebViewRebuildWatchTests>();
        tickCount = 0;
        probeCount = 0;
    }

    [Test]
    public void Probe_NotHandled_ReportsOnceAfterTenSeconds() {
        using WebViewRebuildWatch sut = CreateSut(_ => true);
        sut.Start();
        sut.Enter(WebViewRebuildStep.DisposeOldView);

        // 第 1 秒投遞探測，第 10 秒時等待了 9 秒。
        Advance(10);
        int reportsBeforeThreshold = Reports().Length;
        Advance(1);
        int reportsAtThreshold = Reports().Length;
        Advance(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(reportsBeforeThreshold, Is.Zero);
            Assert.That(reportsAtThreshold, Is.EqualTo(1));
            Assert.That(Reports(), Has.Length.EqualTo(1));
            Assert.That(Reports()[0].Level, Is.EqualTo(LogLevel.Error));
            Assert.That(Reports()[0].Message, Does.Contain("已 10.0 秒").And.Contain("步驟為 DisposeOldView"));
            Assert.That(Reports()[0].Message, Does.Contain("螢幕數量 2").And.Contain("緩衝區狀態 不可用"));
            Assert.That(probeCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Probe_HandledEveryTime_NeverReports() {
        using WebViewRebuildWatch sut = CreateSut(callback => {
            callback();
            return true;
        });
        sut.Start();

        Advance(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(probeCount, Is.EqualTo(30));
            Assert.That(Reports(), Is.Empty);
        }
    }

    [Test]
    public void Probe_TickCountJumps_RestartsWaiting() {
        using WebViewRebuildWatch sut = CreateSut(_ => true);
        sut.Start();
        Advance(5);

        // 這一輪的系統執行時間跳了 6 秒，模擬睡眠後恢復。
        tickCount += 5000;
        Advance(1);
        int reportsAtResume = Reports().Length;
        Advance(9);
        int reportsBeforeThreshold = Reports().Length;
        Advance(1);

        using (Assert.EnterMultipleScope()) {
            Assert.That(reportsAtResume, Is.Zero);
            Assert.That(reportsBeforeThreshold, Is.Zero);
            Assert.That(Reports(), Has.Length.EqualTo(1));
        }
    }

    [Test]
    public void Probe_DispatcherShuttingDown_StopsWithoutReport() {
        using WebViewRebuildWatch sut = CreateSut(_ => false);
        sut.Start();

        Advance(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(probeCount, Is.EqualTo(1));
            Assert.That(Reports(), Is.Empty);
        }
    }

    [Test]
    public void Probe_Throws_LogsEvent4124OnceAndStops() {
        using WebViewRebuildWatch sut = CreateSut(_ => throw new InvalidOperationException("boom"));
        sut.Start();

        Advance(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(logger.Of(LogLevel.Warning).Select(entry => entry.EventId.Id), Is.EqualTo(new[] { 4124 }));
            Assert.That(probeCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Probe_ReadEnvironmentThrows_ReportsUnknownValues() {
        using WebViewRebuildWatch sut = CreateSut(_ => true, () => throw new InvalidOperationException("environment"));
        sut.Start();

        Advance(11);

        Assert.That(Reports().Single().Message, Does.Contain("螢幕數量 未知").And.Contain("緩衝區狀態 未知"));
    }

    [Test]
    public void Dispose_ProbePending_StopsWithoutReport() {
        WebViewRebuildWatch sut = CreateSut(_ => true);
        sut.Start();
        Advance(2);

        sut.Dispose();
        Advance(30);

        Assert.That(Reports(), Is.Empty);
    }

    [Test]
    public void Watch_LoggerThrows_DoesNotThrow() {
        WebViewRebuildWatch sut = new(
            time,
            new ThrowingLogger(),
            new WebViewRebuildWatchOptions(),
            () => new WebViewRebuildEnvironment(2, true),
            _ => true,
            () => tickCount
        );

        Assert.DoesNotThrow(() => {
            sut.Start();
            sut.Enter(WebViewRebuildStep.DisposeOldView);
            sut.Enter(WebViewRebuildStep.RemoveOldView);
            Advance(11);
            sut.Dispose();
        });
    }

    [Test]
    public async Task RebuildAsync_StepBlocksUiThread_ReportsFromAnotherThreadWhileBlockedAsync() {
        using ManualResetEventSlim release = new();
        using DispatcherThread uiThread = new();
        ThreadRecordingLogger recording = new();
        BlockingSurface surface = new(uiThread.Dispatcher, release);

        // ResumeGap 保留預設值，避免排程延遲被當成睡眠恢復。
        WebViewRebuilder<object> sut = new(
            surface,
            new WebViewReleaser(TimeSpan.FromSeconds(5), TimeProvider.System, recording),
            new WebViewRouteRestorer(TimeProvider.System, recording, (_, _) => { }),
            TimeProvider.System,
            recording,
            new WebViewRebuildWatchOptions {
                ProbeInterval = TimeSpan.FromMilliseconds(20),
                UnresponsiveThreshold = TimeSpan.FromMilliseconds(200)
            }
        );

        Task rebuild = uiThread.Dispatcher.InvokeAsync(() => sut.RebuildAsync(["test"])).Task.Unwrap();
        (int ThreadId, string Message) report;
        try {
            report = await recording.Report.WaitAsync(TimeSpan.FromSeconds(30));
        } finally {
            release.Set();
        }

        await rebuild.WaitAsync(TimeSpan.FromSeconds(30));

        using (Assert.EnterMultipleScope()) {
            Assert.That(report.ThreadId, Is.Not.EqualTo(uiThread.Dispatcher.Thread.ManagedThreadId));
            Assert.That(report.Message, Does.Contain("步驟為 DisposeOldView"));
            Assert.That(report.Message, Does.Match(@"UI 執行緒已 \d+\.\d 秒沒有回應"));
            Assert.That(report.Message, Does.Contain("螢幕數量 2").And.Contain("緩衝區狀態 可用"));
        }
    }

    [Test]
    public void Start_FirstEnvironmentReadBlocks_ReportsReadEnvironmentWithUnknownValues() {
        using WebViewRebuildWatch sut = CreateSut(_ => true, () => {
            Advance(11);
            return new WebViewRebuildEnvironment(2, false);
        });

        sut.Start();

        Assert.That(
            Reports().Single().Message,
            Does.Contain("步驟為 ReadEnvironment").And.Contain("螢幕數量 未知").And.Contain("緩衝區狀態 未知")
        );
    }

    [Test]
    public void CaptureEnvironment_SecondReadBlocks_ReportsPreviousSnapshot() {
        bool isBlocking = false;
        using WebViewRebuildWatch sut = CreateSut(_ => true, () => {
            if (isBlocking) {
                Advance(11);
                return new WebViewRebuildEnvironment(3, true);
            }

            return new WebViewRebuildEnvironment(2, false);
        });
        sut.Start();
        isBlocking = true;

        sut.CaptureEnvironment();

        Assert.That(
            Reports().Single().Message,
            Does.Contain("步驟為 ReadEnvironment").And.Contain("螢幕數量 2").And.Contain("緩衝區狀態 不可用")
        );
    }

    [Test]
    public void Probe_StateChangesWhileLogging_ReportKeepsValuesAtDecision() {
        WebViewRebuildWatch? sut = null;
        int monitorCount = 2;
        List<string> messages = [];
        CallbackLogger log = new((eventId, format) => {
            if (eventId == 4123) {
                monitorCount = 5;
                sut!.Enter(WebViewRebuildStep.RemoveOldView);
                sut.CaptureEnvironment();
                messages.Add(format());
            }
        });
        sut = CreateSut(_ => true, () => new WebViewRebuildEnvironment(monitorCount, false), log);
        using (sut) {
            sut.Start();
            sut.Enter(WebViewRebuildStep.DisposeOldView);

            Advance(11);
        }

        Assert.That(
            messages.Single(),
            Does.Contain("步驟為 DisposeOldView（已經過 11.0 秒）").And.Contain("螢幕數量 2")
        );
    }

    [Test]
    public void Enter_ProbeRunsWhileLoggingPreviousStep_ReportsNewStep() {
        List<string> reports = [];
        CallbackLogger log = new((eventId, format) => {
            if (eventId == 4122) {
                Advance(1);
            } else if (eventId == 4123) {
                reports.Add(format());
            }
        });
        using WebViewRebuildWatch sut = CreateSut(_ => true, logOverride: log);
        sut.Start();
        sut.Enter(WebViewRebuildStep.DisposeOldView);
        Advance(10);

        sut.Enter(WebViewRebuildStep.RemoveOldView);

        Assert.That(reports.Single(), Does.Contain("步驟為 RemoveOldView"));
    }

    [Test]
    public async Task Probe_LoggerBlocksOnReport_EnterAndDisposeCompleteAsync() {
        using ManualResetEventSlim release = new();
        TaskCompletionSource reporting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CallbackLogger log = new((eventId, _) => {
            if (eventId == 4123) {
                reporting.TrySetResult();
                release.Wait(TimeSpan.FromSeconds(30));
            }
        });
        WebViewRebuildWatch sut = CreateSut(_ => true, logOverride: log);
        sut.Start();
        Task advance = Task.Run(() => Advance(11));
        try {
            await reporting.Task.WaitAsync(TimeSpan.FromSeconds(30));

            await Task.Run(() => {
                sut.Enter(WebViewRebuildStep.RemoveOldView);
                sut.Dispose();
            }).WaitAsync(TimeSpan.FromSeconds(30));

            Assert.That(advance.IsCompleted, Is.False);
        } finally {
            release.Set();
        }

        await advance.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Test]
    public void Probe_HandledBeforeThreshold_RestartsWaiting() {
        Action? handled = null;
        using WebViewRebuildWatch sut = CreateSut(callback => {
            handled = callback;
            return true;
        });
        sut.Start();
        Advance(5);

        handled!();
        Advance(10);

        Assert.That(Reports(), Is.Empty);
    }

    [Test]
    public void Probe_UiShutdownStartsWhilePending_StopsWithoutReport() {
        bool isShuttingDown = false;
        using WebViewRebuildWatch sut = CreateSut(_ => true, isUiShutdownStarted: () => isShuttingDown);
        sut.Start();
        Advance(2);

        isShuttingDown = true;
        Advance(30);

        using (Assert.EnterMultipleScope()) {
            Assert.That(Reports(), Is.Empty);
            Assert.That(logger.Of(LogLevel.Warning), Is.Empty);
            Assert.That(probeCount, Is.EqualTo(1));
        }
    }

    private WebViewRebuildWatch CreateSut(
        Func<Action, bool> tryPostProbe,
        Func<WebViewRebuildEnvironment>? readEnvironment = null,
        ILogger? logOverride = null,
        Func<bool>? isUiShutdownStarted = null
    ) {
        return new WebViewRebuildWatch(
            time,
            logOverride ?? logger,
            new WebViewRebuildWatchOptions(),
            readEnvironment ?? (() => new WebViewRebuildEnvironment(2, false)),
            callback => {
                probeCount++;
                return tryPostProbe(callback);
            },
            () => tickCount,
            isUiShutdownStarted
        );
    }

    private void Advance(int seconds) {
        // 每次只推進一個探測週期，系統執行時間同步前進。
        for (int i = 0; i < seconds; i++) {
            tickCount += 1000;
            time.Advance(TimeSpan.FromSeconds(1));
        }
    }

    private ListLogger<WebViewRebuildWatchTests>.LogEntry[] Reports() {
        return [.. logger.Entries.Where(entry => entry.EventId.Id == 4123)];
    }

    private sealed class ThrowingLogger : ILogger {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull {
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
            throw new InvalidOperationException("logger");
        }
    }

    private sealed class CallbackLogger : ILogger {
        private readonly Action<int, Func<string>> onLog;

        public CallbackLogger(Action<int, Func<string>> onLog) {
            this.onLog = onLog;
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull {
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
            onLog(eventId.Id, () => formatter(state, exception));
        }
    }

    private sealed class ThreadRecordingLogger : ILogger {
        private readonly TaskCompletionSource<(int ThreadId, string Message)> report
            = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<(int ThreadId, string Message)> Report => report.Task;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull {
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
            if (eventId.Id == 4123) {
                report.TrySetResult((Environment.CurrentManagedThreadId, formatter(state, exception)));
            }
        }
    }

    private sealed class DispatcherThread : IDisposable {
        private readonly Thread thread;

        public DispatcherThread() {
            TaskCompletionSource<Dispatcher> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
            thread = new Thread(() => {
                ready.SetResult(Dispatcher.CurrentDispatcher);
                Dispatcher.Run();
            }) {
                IsBackground = true
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Dispatcher = ready.Task.GetAwaiter().GetResult();
        }

        public Dispatcher Dispatcher { get; }

        public void Dispose() {
            Dispatcher.InvokeShutdown();
            thread.Join(TimeSpan.FromSeconds(5));
        }
    }

    /// <summary>
    /// 正常釋放時同步阻塞 UI 執行緒，之後的探測投遞到真實的 Dispatcher。
    /// 阻塞前的探測視為立即處理，等待時間只從阻塞之後起算，結果不受前面步驟的執行速度影響。
    /// </summary>
    private sealed class BlockingSurface : IWebViewSurface<object> {
        private readonly Dispatcher dispatcher;
        private readonly ManualResetEventSlim release;
        private volatile bool isBlocking;

        public BlockingSurface(Dispatcher dispatcher, ManualResetEventSlim release) {
            this.dispatcher = dispatcher;
            this.release = release;
        }

        public object Current { get; } = new();

        public bool IsUiShutdownStarted => false;

        public Task<string?> CaptureRouteAsync(object view) {
            return Task.FromResult<string?>(null);
        }

        public object CreateAndAttachNew() {
            return new object();
        }

        public void RemoveHalfBuilt() {
        }

        public void Collapse(object view) {
        }

        public void DetachPrompts() {
        }

        public ValueTask DisposeAsync(object view) {
            isBlocking = true;
            release.Wait();
            return ValueTask.CompletedTask;
        }

        public bool ForceDispose(object view) {
            return true;
        }

        public void Remove(object view) {
        }

        public Task<bool> TryDispatchAsync(object view, Action<IServiceProvider> work) {
            return Task.FromResult(true);
        }

        public bool IsTargetValid(object view) {
            return true;
        }

        public WebViewRebuildEnvironment ReadEnvironment(object view) {
            return new WebViewRebuildEnvironment(2, true);
        }

        public bool TryPostProbe(Action callback) {
            if (!isBlocking) {
                callback();
                return true;
            }

            _ = dispatcher.BeginInvoke(DispatcherPriority.Send, callback);
            return true;
        }
    }
}
