using System.Collections.Concurrent;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Power;

[TestFixture]
public sealed class ExecutionStateWorkerTests {
    private const uint Continuous = 0x80000000;
    private const uint SystemRequired = 0x1;
    private const uint DisplayRequired = 0x2;

    // 驗證「沒有發生呼叫」時給工作者處理喚醒的時間；沒有可觀察的事件能表示工作者已閒置，因此只有這類否定斷言使用有界等待。
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(100);

    private FakeExecutionStateApi api = null!;
    private ListLogger<ExecutionStateWorkerTests> logger = null!;

    [SetUp]
    public void SetUp() {
        api = new FakeExecutionStateApi();
        logger = new ListLogger<ExecutionStateWorkerTests>();
    }

    [Test]
    public async Task SetDesired_True_CallsApiWithContinuousAndSystemRequiredAsync() {
        using ExecutionStateWorker sut = new(api, false, logger);

        sut.SetDesired(true);
        await api.WaitForCallsAsync(1);

        Assert.That(api.Calls.Single().Flags, Is.EqualTo(Continuous | SystemRequired));
    }

    [Test]
    public async Task SetDesired_KeepDisplayOn_AddsDisplayRequiredAsync() {
        using ExecutionStateWorker sut = new(api, true, logger);

        sut.SetDesired(true);
        await api.WaitForCallsAsync(1);

        Assert.That(api.Calls.Single().Flags, Is.EqualTo(Continuous | SystemRequired | DisplayRequired));
    }

    [Test]
    public async Task SetDesired_TrueThenFalse_CallsApiWithContinuousOnlyAsync() {
        using ExecutionStateWorker sut = new(api, false, logger);

        sut.SetDesired(true);
        await api.WaitForCallsAsync(1);
        sut.SetDesired(false);
        await api.WaitForCallsAsync(2);

        Assert.That(api.Calls.Select(call => call.Flags), Is.EqualTo(new[] { Continuous | SystemRequired, Continuous }));
    }

    [Test]
    public async Task AllApiCalls_RunOnSameDedicatedThreadNotCallerThreadAsync() {
        using ExecutionStateWorker sut = new(api, false, logger);
        Thread? callerA = null;
        Thread? callerB = null;

        await Task.Run(() => {
            callerA = Thread.CurrentThread;
            sut.SetDesired(true);
        });
        await api.WaitForCallsAsync(1);
        await Task.Run(() => {
            callerB = Thread.CurrentThread;
            sut.SetDesired(false);
        });
        await api.WaitForCallsAsync(2);

        Thread worker = api.Calls[0].Thread;
        using (Assert.EnterMultipleScope()) {
            Assert.That(api.Calls[1].Thread, Is.SameAs(worker));
            Assert.That(worker, Is.Not.SameAs(callerA));
            Assert.That(worker, Is.Not.SameAs(callerB));
            Assert.That(worker.Name, Is.EqualTo("DesktopKit.SleepPrevention"));
            Assert.That(worker.IsBackground, Is.True);
            Assert.That(worker.IsAlive, Is.True, "兩次呼叫之間工作者執行緒仍存活。");
        }
    }

    [Test]
    public async Task RapidToggles_CoalesceToLastValueAsync() {
        api.BlockFirstCall();
        using ExecutionStateWorker sut = new(api, false, logger);

        sut.SetDesired(true);
        await api.WaitForCallsAsync(1);
        sut.SetDesired(false);
        sut.SetDesired(true);
        sut.SetDesired(false);
        api.ReleaseFirstCall();
        await api.WaitForCallsAsync(2);
        // 「之後沒有多餘的呼叫」沒有可等待的事件，只能給工作者一段時間處理剩餘的喚醒。
        await Task.Delay(QuietPeriod);

        Assert.That(api.Calls.Select(call => call.Flags), Is.EqualTo(new[] { Continuous | SystemRequired, Continuous }));
    }

    [Test]
    public async Task Dispose_WhileActive_ClearsStateOnWorkerThreadBeforeExitAsync() {
        ExecutionStateWorker sut = new(api, false, logger);
        sut.SetDesired(true);
        await api.WaitForCallsAsync(1);

        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(api.Calls, Has.Count.EqualTo(2));
            Assert.That(api.Calls[1].Flags, Is.EqualTo(Continuous));
            Assert.That(api.Calls[1].Thread, Is.SameAs(api.Calls[0].Thread));
        }
    }

    [Test]
    public async Task Default_NoDesired_NeverCallsApiAsync() {
        using ExecutionStateWorker sut = new(api, false, logger);

        await Task.Delay(QuietPeriod);
        sut.SetDesired(false);
        await Task.Delay(QuietPeriod);

        Assert.That(api.Calls, Is.Empty);
    }

    [Test]
    public async Task Api_ReturnsFailure_LogsEvent4943AndRetriesOnNextChangeAsync() {
        api.FailNextCalls(1);
        using ExecutionStateWorker sut = new(api, false, logger);

        sut.SetDesired(true);
        await api.WaitForCallsAsync(1);
        sut.SetDesired(true);
        await api.WaitForCallsAsync(2);

        using (Assert.EnterMultipleScope()) {
            Assert.That(api.Calls, Has.Count.EqualTo(2));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4943), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task Logger_Throws_WorkerKeepsRunningAndStillClearsOnDisposeAsync() {
        ExecutionStateWorker sut = new(api, false, new ThrowingLogger());

        sut.SetDesired(true);
        await api.WaitForCallsAsync(1);
        sut.SetDesired(false);
        await api.WaitForCallsAsync(2);
        sut.SetDesired(true);
        await api.WaitForCallsAsync(3);
        sut.Dispose();

        Assert.That(
            api.Calls.Select(call => call.Flags),
            Is.EqualTo(new[] { Continuous | SystemRequired, Continuous, Continuous | SystemRequired, Continuous })
        );
    }

    [Test]
    public async Task Api_Throws_WorkerKeepsRunningAndRetriesOnNextChangeAsync() {
        api.ThrowOnNextCalls(1);
        using ExecutionStateWorker sut = new(api, false, logger);

        sut.SetDesired(true);
        await api.WaitForCallsAsync(1);
        sut.SetDesired(true);
        await api.WaitForCallsAsync(2);

        Assert.That(api.Calls.Select(call => call.Flags), Is.EqualTo(new[] { Continuous | SystemRequired, Continuous | SystemRequired }));
    }

    [Test]
    public void Dispose_CalledTwice_DoesNotThrow() {
        ExecutionStateWorker sut = new(api, false, logger);

        sut.Dispose();

        Assert.That(() => sut.Dispose(), Throws.Nothing);
    }

    /// <summary>
    /// 測試用的執行需求接縫：記錄每次呼叫的旗標與執行緒，可阻塞第一次呼叫或讓呼叫失敗。
    /// </summary>
    private sealed class FakeExecutionStateApi : IExecutionStateApi {
        private readonly ConcurrentQueue<(uint Flags, Thread Thread)> calls = new();
        private readonly SemaphoreSlim called = new(0);
        private readonly ManualResetEventSlim firstCallGate = new(true);
        private int failuresRemaining;
        private int throwsRemaining;

        internal IReadOnlyList<(uint Flags, Thread Thread)> Calls => [.. calls];

        // 第一次呼叫阻塞到 ReleaseFirstCall，用來驗證多次快速變更合併為最後一個值。
        internal void BlockFirstCall() {
            firstCallGate.Reset();
        }

        internal void ReleaseFirstCall() {
            firstCallGate.Set();
        }

        internal void FailNextCalls(int count) {
            Volatile.Write(ref failuresRemaining, count);
        }

        internal void ThrowOnNextCalls(int count) {
            Volatile.Write(ref throwsRemaining, count);
        }

        public bool TrySet(uint flags) {
            calls.Enqueue((flags, Thread.CurrentThread));
            called.Release();
            firstCallGate.Wait();

            if (Interlocked.Decrement(ref throwsRemaining) >= 0) {
                throw new InvalidOperationException("api");
            }

            return Interlocked.Decrement(ref failuresRemaining) < 0;
        }

        // 等待累計的呼叫次數達到指定值，上限 5 秒。
        internal async Task WaitForCallsAsync(int count) {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
            while (calls.Count < count) {
                await called.WaitAsync(timeout.Token);
            }
        }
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
}
