using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using CloudyWing.DesktopKit.Tests.Support;
using CloudyWing.DesktopKit.Wpf.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Dialogs;

[TestFixture]
public sealed class WpfClipboardServiceTests {
    private static readonly COMException Busy = new("busy", unchecked((int)0x800401D0));

    private FakeUiAsyncDispatcher dispatcher = null!;
    private FakeAccessor accessor = null!;
    private SignalingTimeProvider time = null!;
    private ListLogger<WpfClipboardService> logger = null!;

    [SetUp]
    public void SetUp() {
        dispatcher = new FakeUiAsyncDispatcher();
        accessor = new FakeAccessor();
        time = new SignalingTimeProvider();
        logger = new ListLogger<WpfClipboardService>();
    }

    [TearDown]
    public void TearDown() {
        dispatcher.Dispose();
    }

    [Test]
    public async Task TrySetTextAsync_Succeeds_ReturnsTrueWithSingleAttemptAsync() {
        WpfClipboardService sut = CreateSut();

        bool result = await sut.TrySetTextAsync("文字");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(accessor.SetAttempts, Is.EqualTo(1));
            Assert.That(accessor.Text, Is.EqualTo("文字"));
        }
    }

    [Test]
    public async Task TrySetTextAsync_BusyTwiceThenSucceeds_ReturnsTrueAfterThreeAttemptsAsync() {
        accessor.SetFailures.Enqueue(Busy);
        accessor.SetFailures.Enqueue(Busy);
        WpfClipboardService sut = CreateSut();

        Task<bool> task = sut.TrySetTextAsync("文字");
        TimeSpan firstDelay = await time.WaitForNextTimerAsync(CancellationToken.None);
        int probe = await dispatcher.InvokeAsync(() => 42).WaitAsync(TimeSpan.FromSeconds(5));
        time.Advance(firstDelay);
        await time.AdvanceUntilCompletedAsync(task);

        using (Assert.EnterMultipleScope()) {
            Assert.That(await task, Is.True);
            Assert.That(accessor.SetAttempts, Is.EqualTo(3));
            Assert.That(accessor.SetThreadIds, Has.All.EqualTo(dispatcher.UiThreadId));
            Assert.That(probe, Is.EqualTo(42), "重試等待期間 UI 執行緒仍可處理其他工作。");
        }
    }

    [Test]
    public async Task TrySetTextAsync_BusyEveryAttempt_ReturnsFalseAfterMaxAttemptsAsync() {
        accessor.AlwaysFail = Busy;
        WpfClipboardService sut = CreateSut();
        DateTimeOffset start = time.GetUtcNow();

        Task<bool> task = sut.TrySetTextAsync("文字");
        await time.AdvanceUntilCompletedAsync(task);

        using (Assert.EnterMultipleScope()) {
            Assert.That(await task, Is.False);
            Assert.That(accessor.SetAttempts, Is.EqualTo(5));
            Assert.That(time.GetUtcNow() - start, Is.EqualTo(TimeSpan.FromMilliseconds(400)));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4832), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task TryGetTextAsync_ReturnsTextAsync() {
        accessor.Text = "剪貼簿";
        WpfClipboardService sut = CreateSut();

        string? result = await sut.TryGetTextAsync();

        Assert.That(result, Is.EqualTo("剪貼簿"));
    }

    [Test]
    public async Task TryGetTextAsync_BusyThenSucceeds_ReturnsTextAsync() {
        accessor.Text = "剪貼簿";
        accessor.GetFailures.Enqueue(Busy);
        WpfClipboardService sut = CreateSut();

        Task<string?> task = sut.TryGetTextAsync();
        await time.AdvanceUntilCompletedAsync(task);

        Assert.That(await task, Is.EqualTo("剪貼簿"));
    }

    [Test]
    public async Task TryGetTextAsync_CustomMaxAttemptsAndDelay_AreUsedAsync() {
        accessor.AlwaysFail = Busy;
        WpfClipboardService sut = CreateSut(new WpfClipboardOptions { MaxAttempts = 3, RetryDelay = TimeSpan.FromSeconds(2) });
        DateTimeOffset start = time.GetUtcNow();

        Task<string?> task = sut.TryGetTextAsync();
        await time.AdvanceUntilCompletedAsync(task);

        using (Assert.EnterMultipleScope()) {
            Assert.That(await task, Is.Null);
            Assert.That(accessor.ContainsAttempts, Is.EqualTo(3));
            Assert.That(time.GetUtcNow() - start, Is.EqualTo(TimeSpan.FromSeconds(4)));
        }
    }

    [Test]
    public void TrySetTextAsync_NullText_ThrowsArgumentNullExceptionSynchronously() {
        WpfClipboardService sut = CreateSut();

        Assert.Throws<ArgumentNullException>(() => sut.TrySetTextAsync(null!));
    }

    [Test]
    public async Task TrySetTextAsync_NonTransientError_ReturnsFalseWithoutRetryAndLogsEvent4832Async() {
        accessor.SetFailures.Enqueue(new COMException("bad data", unchecked((int)0x800401D3)));
        WpfClipboardService sut = CreateSut();

        bool result = await sut.TrySetTextAsync("文字");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(accessor.SetAttempts, Is.EqualTo(1));
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4832), Is.EqualTo(1));
        }
    }

    [Test]
    public async Task TryGetTextAsync_NoText_ReturnsNullWithoutRetryAsync() {
        accessor.HasText = false;
        WpfClipboardService sut = CreateSut();

        string? result = await sut.TryGetTextAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.Null);
            Assert.That(accessor.GetAttempts, Is.EqualTo(0));
            Assert.That(accessor.ContainsAttempts, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task TryGetTextAsync_BusyEveryAttempt_ReturnsNullAsync() {
        accessor.AlwaysFail = Busy;
        WpfClipboardService sut = CreateSut();

        Task<string?> task = sut.TryGetTextAsync();
        await time.AdvanceUntilCompletedAsync(task);

        Assert.That(await task, Is.Null);
    }

    [Test]
    public async Task TrySetTextAsync_TokenCancelledDuringRetryDelay_ThrowsOperationCanceledExceptionAsync() {
        accessor.AlwaysFail = Busy;
        WpfClipboardService sut = CreateSut();
        using CancellationTokenSource cancellation = new();

        Task<bool> task = sut.TrySetTextAsync("文字", cancellation.Token);
        await time.WaitForNextTimerAsync(CancellationToken.None);
        await cancellation.CancelAsync();

        await Assert.CatchAsync<OperationCanceledException>(async () => await task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Test]
    public async Task TrySetTextAsync_EmptyText_PassesToAccessorAndAccessorArgumentExceptionReturnsFalseAsync() {
        accessor.SetFailures.Enqueue(new ArgumentException("empty"));
        WpfClipboardService sut = CreateSut();

        bool result = await sut.TrySetTextAsync("");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(accessor.SetAttempts, Is.EqualTo(1));
            Assert.That(accessor.LastSetText, Is.EqualTo(""));
        }
    }

    [Test]
    public async Task TrySetTextAsync_DispatcherAbortsQueuedWork_ReturnsFalseAndLogsWarningAsync() {
        dispatcher.AbortQueuedWork = true;
        WpfClipboardService sut = CreateSut();

        bool result = await sut.TrySetTextAsync("文字");

        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.False);
            Assert.That(accessor.SetAttempts, Is.EqualTo(0));
            Assert.That(logger.Of(LogLevel.Warning).Any(entry => entry.EventId.Id == 4832), Is.True);
        }
    }

    [Test]
    public async Task TryGetTextAsync_DispatcherAbortsQueuedWork_ReturnsNullAsync() {
        dispatcher.AbortQueuedWork = true;
        WpfClipboardService sut = CreateSut();

        string? result = await sut.TryGetTextAsync();

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task TrySetTextAsync_DispatcherAbortsWhileTokenCancelled_StillThrowsOperationCanceledExceptionAsync() {
        WpfClipboardService sut = CreateSut();
        using CancellationTokenSource cancellation = new();
        dispatcher.BeforeRun = cancellation.Cancel;
        dispatcher.AbortQueuedWork = true;

        await Assert.CatchAsync<OperationCanceledException>(async () => await sut.TrySetTextAsync("文字", cancellation.Token));
    }

    [TestCase(0, 100)]
    [TestCase(-1, 100)]
    [TestCase(5, -1)]
    public void Constructor_InvalidOptions_Throws(int maxAttempts, int delayMilliseconds) {
        WpfClipboardOptions options = new() { MaxAttempts = maxAttempts, RetryDelay = TimeSpan.FromMilliseconds(delayMilliseconds) };

        Assert.Throws<ArgumentOutOfRangeException>(() => CreateSut(options));
    }

    [TestCase(4294967295d)]
    [TestCase(1e14)]
    public void Constructor_RetryDelayAboveTimerLimit_ThrowsArgumentOutOfRangeException(double delayMilliseconds) {
        WpfClipboardOptions options = new() { RetryDelay = TimeSpan.FromMilliseconds(delayMilliseconds) };

        Assert.Throws<ArgumentOutOfRangeException>(() => CreateSut(options));
    }

    [Test]
    public void Constructor_RetryDelayAtTimerLimit_DoesNotThrow() {
        WpfClipboardOptions options = new() { RetryDelay = TimeSpan.FromMilliseconds(uint.MaxValue - 1d) };

        Assert.DoesNotThrow(() => CreateSut(options));
    }

    private WpfClipboardService CreateSut(WpfClipboardOptions? options = null) {
        return new WpfClipboardService(dispatcher, accessor, time, options, logger);
    }

    private sealed class FakeAccessor : IClipboardAccessor {
        public Queue<Exception> SetFailures { get; } = [];

        public Queue<Exception> GetFailures { get; } = [];

        public Exception? AlwaysFail { get; set; }

        public string? Text { get; set; }

        public bool HasText { get; set; } = true;

        public string? LastSetText { get; private set; }

        public int SetAttempts { get; private set; }

        public int GetAttempts { get; private set; }

        public int ContainsAttempts { get; private set; }

        public List<int> SetThreadIds { get; } = [];

        public void SetText(string text) {
            SetAttempts++;
            SetThreadIds.Add(Environment.CurrentManagedThreadId);
            LastSetText = text;
            if (AlwaysFail is not null) {
                throw AlwaysFail;
            }

            if (SetFailures.TryDequeue(out Exception? failure)) {
                throw failure;
            }

            Text = text;
        }

        public bool ContainsText() {
            ContainsAttempts++;
            if (AlwaysFail is not null) {
                throw AlwaysFail;
            }

            return HasText;
        }

        public string? GetText() {
            GetAttempts++;
            if (GetFailures.TryDequeue(out Exception? failure)) {
                throw failure;
            }

            return Text;
        }
    }

    /// <summary>
    /// 測試用的 UI 執行緒切換：委派在一條獨立的具名執行緒上依序執行，用來驗證呼叫在 UI 執行緒之外與之內的行為。
    /// </summary>
    private sealed class FakeUiAsyncDispatcher : IUiAsyncDispatcher, IDisposable {
        private readonly BlockingCollection<Action> queue = [];
        private readonly Thread thread;
        private int invokeCalls;

        internal FakeUiAsyncDispatcher() {
            thread = new Thread(() => {
                foreach (Action action in queue.GetConsumingEnumerable()) {
                    action();
                }
            }) {
                IsBackground = true,
                Name = "FakeUiThread"
            };
            thread.Start();
            UiThreadId = thread.ManagedThreadId;
        }

        internal int UiThreadId { get; }

        internal int InvokeCalls => Volatile.Read(ref invokeCalls);

        // 在 UI 執行緒執行委派之前呼叫，讓測試在「已切換、尚未執行」之間插入動作。
        internal Action? BeforeRun { get; set; }

        public bool HasShutdownStarted { get; set; }

        // 模擬 Dispatcher 關閉：排入的委派不會執行，回傳的工作以取消結束。
        internal bool AbortQueuedWork { get; set; }

        public bool CheckAccess() {
            return Environment.CurrentManagedThreadId == UiThreadId;
        }

        public Task<T> InvokeAsync<T>(Func<T> function) {
            Interlocked.Increment(ref invokeCalls);
            if (AbortQueuedWork) {
                BeforeRun?.Invoke();
                return Task.FromCanceled<T>(new CancellationToken(true));
            }

            if (CheckAccess()) {
                try {
                    return Task.FromResult(function());
                } catch (Exception exception) {
                    return Task.FromException<T>(exception);
                }
            }

            TaskCompletionSource<T> source = new(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Add(() => {
                try {
                    BeforeRun?.Invoke();
                    source.SetResult(function());
                } catch (Exception exception) {
                    source.SetException(exception);
                }
            });
            return source.Task;
        }

        public void Dispose() {
            queue.CompleteAdding();
            thread.Join(TimeSpan.FromSeconds(5));
            queue.Dispose();
        }
    }
}
