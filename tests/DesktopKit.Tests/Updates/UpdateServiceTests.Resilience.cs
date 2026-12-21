using CloudyWing.DesktopKit.Updates;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

public sealed partial class UpdateServiceTests {
    [Test]
    public async Task ApplyOnExitAsync_CalledFromContextThatNeverPumps_DoesNotDeadlock() {
        options.ApplyUpdateOnExit = true;
        hooks.Add(new YieldingHook());
        UpdateService service = await CreateReadyServiceAsync();

        // 模擬 WPF 的 OnExit：呼叫端所在的同步內容在等待期間不會處理任何續行。
        Task<UpdateApplyResult> blockedCaller = Task.Run(() => {
            SynchronizationContext.SetSynchronizationContext(new NeverPumpedSynchronizationContext());
            return service.ApplyOnExitAsync().GetAwaiter().GetResult();
        });
        Task completed = await Task.WhenAny(blockedCaller, Task.Delay(TimeSpan.FromSeconds(10)));

        Assert.That(completed, Is.SameAs(blockedCaller), "關閉時套用在同步等待下沒有完成。");
        Assert.That((await blockedCaller).Status, Is.EqualTo(UpdateApplyStatus.Started));
    }

    [Test]
    public async Task CheckAsync_FeedProviderThrows_ShowsDedicatedMessageNotInvalidSource() {
        feedProvider.GetCustomFeedUrl().Throws(new IOException("settings file is locked"));
        UpdateService service = CreateService();

        UpdateState result = await service.CheckAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Phase, Is.EqualTo(UpdatePhase.Failed));
            Assert.That(result.FailureKind, Is.EqualTo(UpdateFailureKind.Check));
            Assert.That(result.FailureReason, Is.EqualTo("無法取得自訂更新來源，請稍後再試。"));
            Assert.That(result.FailureReason, Does.Not.Contain("HTTPS"));
            Assert.That(result.FailureReason, Does.Not.Contain("locked"));
        }
        await engine.DidNotReceiveWithAnyArgs().CheckAsync(default!, default);
    }

    [Test]
    public async Task ApplyAndRestartAsync_FeedProviderThrows_ReturnsFailedWithDedicatedMessageAndKeepsReady() {
        IUpdateApplyHook hook = Substitute.For<IUpdateApplyHook>();
        hook.BeforeApplyAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(UpdateHookResult.Success));
        hooks.Add(hook);
        UpdateService service = await CreateReadyServiceAsync();
        bool feedUnavailable = true;
        feedProvider.GetCustomFeedUrl().Returns(_ => feedUnavailable
            ? throw new IOException("settings file is locked")
            : (string?)null
        );

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Failed));
            Assert.That(result.Status, Is.Not.EqualTo(UpdateApplyStatus.SourceChanged));
            Assert.That(result.Reason, Is.EqualTo("無法取得自訂更新來源，請稍後再試。"));
            Assert.That(result.Reason, Does.Not.Contain("更新來源已變更"));
            Assert.That(result.Reason, Does.Not.Contain("locked"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
        await gate.DidNotReceiveWithAnyArgs().EnterAsync(default);
        await hook.DidNotReceiveWithAnyArgs().BeforeApplyAsync(default);

        feedUnavailable = false;
        UpdateApplyResult retry = await service.ApplyAndRestartAsync();

        Assert.That(retry.Status, Is.EqualTo(UpdateApplyStatus.Started));
        engine.Received(1).ApplyAndRestart(Arg.Any<UpdateOffer>());
    }

    [Test]
    public async Task ApplyAndRestartAsync_SourceBecomesInvalid_StillReturnsSourceChanged() {
        UpdateService service = await CreateReadyServiceAsync();
        feedProvider.GetCustomFeedUrl().Returns("http://x");

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.SourceChanged));
            Assert.That(result.Reason, Is.EqualTo("更新來源已變更，請重新檢查更新。"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
    }

    [Test]
    public async Task ApplyAndRestartAsync_LeaseDisposeThrows_ReleasesOperationLock() {
        IAsyncDisposable lease = Substitute.For<IAsyncDisposable>();
        lease.DisposeAsync().Returns(_ => ValueTask.FromException(new InvalidOperationException("coordinator disposed")));
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(UpdateApplyGateResult.Granted(lease)));
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();
        UpdateState afterwards = await service.CheckAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Started));
        Assert.That(afterwards.Phase, Is.EqualTo(UpdatePhase.Ready));
        await engine.Received(2).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ApplyOnExitAsync_HasPendingUpdateThrows_ReturnsFailedWithoutThrowing() {
        options.ApplyUpdateOnExit = true;
        engine.HasPendingUpdate.Throws(new InvalidOperationException("updater broken"));
        UpdateService service = CreateService();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Failed));
            Assert.That(result.Reason, Is.EqualTo("無法套用更新，請稍後再試。"));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_GateAvailabilityThrows_ReturnsFailedWithoutThrowing() {
        options.ApplyUpdateOnExit = true;
        UpdateService service = await CreateReadyServiceAsync();
        gate.GetAvailability().Throws(new ObjectDisposedException("coordinator"));

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Failed));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    [Test]
    public async Task ApplyOnExitAsync_ApplyAndRestartInProgress_SkipsWithoutCallingEngine() {
        options.ApplyUpdateOnExit = true;
        TaskCompletionSource<UpdateApplyGateResult> gatePending = new();
        TaskCompletionSource gateEntered = new();
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(_ => {
            gateEntered.TrySetResult();
            return new ValueTask<UpdateApplyGateResult>(gatePending.Task);
        });
        UpdateService service = await CreateReadyServiceAsync();
        Task<UpdateApplyResult> apply = service.ApplyAndRestartAsync();
        await gateEntered.Task;

        UpdateApplyResult exitResult = await service.ApplyOnExitAsync();
        gatePending.SetResult(UpdateApplyGateResult.Granted());
        UpdateApplyResult applyResult = await apply;

        Assert.That(exitResult.Status, Is.EqualTo(UpdateApplyStatus.Skipped));
        Assert.That(applyResult.Status, Is.EqualTo(UpdateApplyStatus.Started));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
        engine.Received(1).ApplyAndRestart(Arg.Any<UpdateOffer>());
    }

    [Test]
    public async Task ApplyAndRestartAsync_ApplyOnExitInProgress_ReturnsNotReady() {
        options.ApplyUpdateOnExit = true;
        TaskCompletionSource<UpdateHookResult> hookPending = new();
        TaskCompletionSource hookEntered = new();
        IUpdateApplyHook hook = Substitute.For<IUpdateApplyHook>();
        hook.BeforeApplyAsync(Arg.Any<CancellationToken>()).Returns(_ => {
            hookEntered.TrySetResult();
            return new ValueTask<UpdateHookResult>(hookPending.Task);
        });
        hooks.Add(hook);
        UpdateService service = await CreateReadyServiceAsync();
        Task<UpdateApplyResult> exitApply = service.ApplyOnExitAsync();
        await hookEntered.Task;

        UpdateApplyResult applyResult = await service.ApplyAndRestartAsync();
        hookPending.SetResult(UpdateHookResult.Success);
        UpdateApplyResult exitResult = await exitApply;

        Assert.That(applyResult.Status, Is.EqualTo(UpdateApplyStatus.NotReady));
        Assert.That(exitResult.Status, Is.EqualTo(UpdateApplyStatus.Started));
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
        engine.Received(1).ApplyOnExit(Arg.Any<UpdateOffer?>());
    }

    [Test]
    public async Task Dispose_ThenTimerFires_DoesNotCheckOrLogError() {
        options.IsPeriodicCheckEnabled = true;
        RecordingLogger logger = new();
        UpdateService service = CreateService(logger);
        service.Start();
        await service.BackgroundCheckTask;

        service.Dispose();
        timeProvider.Advance(TimeSpan.FromHours(48));
        await service.BackgroundCheckTask;

        await engine.Received(1).CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>());
        Assert.That(logger.Count(LogLevel.Error), Is.EqualTo(0));
    }

    [Test]
    public async Task Dispose_WhileCheckInProgress_CompletesWithoutErrorLog() {
        RecordingLogger logger = new();
        TaskCompletionSource<UpdateOffer?> pending = new();
        TaskCompletionSource entered = new();
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>()).Returns(_ => {
            entered.TrySetResult();
            return pending.Task;
        });
        UpdateService service = CreateService(logger);
        service.Start();
        await entered.Task;

        service.Dispose();
        pending.SetResult(null);
        await service.BackgroundCheckTask;

        Assert.That(logger.Count(LogLevel.Error), Is.EqualTo(0));
    }

    [Test]
    public async Task Dispose_WhileCheckInProgressInAutomaticMode_DoesNotStartDownloadAsync() {
        TaskCompletionSource<UpdateOffer?> pending = new();
        TaskCompletionSource entered = new();
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>()).Returns(_ => {
            entered.TrySetResult();
            return pending.Task;
        });
        UpdateService service = CreateService();
        service.Start();
        await entered.Task;

        service.Dispose();
        pending.SetResult(new UpdateOffer { Version = "1.2.3" });
        await service.BackgroundCheckTask;

        await engine.DidNotReceiveWithAnyArgs().DownloadAsync(default!, default!, default);
    }

    private sealed class RecordingLogger : ILogger<UpdateService> {
        private readonly List<LogLevel> levels = [];

        public int Count(LogLevel level) {
            lock (levels) {
                return levels.Count(recorded => recorded == level);
            }
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) {
            lock (levels) {
                levels.Add(logLevel);
            }
        }
    }

    private sealed class YieldingHook : IUpdateApplyHook {
        public async ValueTask<UpdateHookResult> BeforeApplyAsync(CancellationToken cancellationToken) {
            // 沒有 ConfigureAwait(false)，續行會回到目前的同步內容。
            await Task.Yield();
            return UpdateHookResult.Success;
        }
    }

    private sealed class NeverPumpedSynchronizationContext : SynchronizationContext {
        public override void Post(SendOrPostCallback d, object? state) {
            // 故意不處理，模擬被 GetResult() 封鎖的 UI 執行緒。
        }

        public override void Send(SendOrPostCallback d, object? state) {
            // 故意不處理。
        }
    }
}
