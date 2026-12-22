using CloudyWing.DesktopKit.Updates;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

public sealed partial class UpdateServiceTests {
    [Test]
    public async Task ApplyAndRestartAsync_GateGrantedAndHooksSucceed_CallsEngineOnce() {
        IUpdateApplyHook hook = CreateHook(UpdateHookResult.Success);
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Started));
        engine.Received(1).ApplyAndRestart(Arg.Is<UpdateOffer>(offer => offer.Version == "1.2.3"));
        await hook.Received(1).BeforeApplyAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ApplyAndRestartAsync_GateDenied_ReturnsBlockedWithAppReason() {
        UpdateService service = await CreateReadyServiceAsync();
        gate.EnterAsync(Arg.Any<CancellationToken>())
            .Returns(ValueTask.FromResult(UpdateApplyGateResult.Denied("匯出進行中")));

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Blocked));
            Assert.That(result.Reason, Is.EqualTo("匯出進行中"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
    }

    [Test]
    public async Task ApplyAndRestartAsync_GateWaitTimesOut_ReturnsTimedOut() {
        options.ApplyGateTimeout = TimeSpan.FromSeconds(5);
        UpdateService service = await CreateReadyServiceAsync();
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(call => WaitUntilCancelledAsync(call.Arg<CancellationToken>()));

        Task<UpdateApplyResult> apply = service.ApplyAndRestartAsync();
        timeProvider.Advance(TimeSpan.FromSeconds(5));
        UpdateApplyResult result = await apply;

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.TimedOut));
            Assert.That(result.Reason, Is.EqualTo("目前仍有進行中的作業，請稍後再試。"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
    }

    [Test]
    public async Task ApplyAndRestartAsync_CallerCancels_ReturnsCancelled() {
        UpdateService service = await CreateReadyServiceAsync();
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(call => WaitUntilCancelledAsync(call.Arg<CancellationToken>()));
        using CancellationTokenSource cancellation = new();

        Task<UpdateApplyResult> apply = service.ApplyAndRestartAsync(cancellation.Token);
        await cancellation.CancelAsync();
        UpdateApplyResult result = await apply;

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Cancelled));
        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
    }

    [Test]
    public async Task ApplyAndRestartAsync_MultipleHooks_RunInRegistrationOrder() {
        List<string> order = [];
        CreateHook(UpdateHookResult.Success, () => order.Add("first"));
        CreateHook(UpdateHookResult.Success, () => order.Add("second"));
        UpdateService service = await CreateReadyServiceAsync();

        await service.ApplyAndRestartAsync();

        Assert.That(order, Is.EqualTo(new[] { "first", "second" }));
    }

    [Test]
    public async Task ApplyAndRestartAsync_HookFails_ReturnsHookFailedAndReleasesLease() {
        IAsyncDisposable lease = Substitute.For<IAsyncDisposable>();
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(UpdateApplyGateResult.Granted(lease)));
        CreateHook(UpdateHookResult.Failure("尚有未儲存的資料"));
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.HookFailed));
            Assert.That(result.Reason, Is.EqualTo("尚有未儲存的資料"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
        await lease.Received(1).DisposeAsync();
    }

    [Test]
    public async Task ApplyAndRestartAsync_HookThrows_ReturnsHookFailedWithFixedReason() {
        IUpdateApplyHook hook = Substitute.For<IUpdateApplyHook>();
        hook.BeforeApplyAsync(Arg.Any<CancellationToken>()).Throws(new InvalidOperationException("stack detail"));
        hooks.Add(hook);
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.HookFailed));
            Assert.That(result.Reason, Is.EqualTo("套用前的準備作業失敗，已取消套用。"));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
    }

    [Test]
    public async Task ApplyAndRestartAsync_EngineThrows_ReturnsFailedAndRestoresReady() {
        IAsyncDisposable lease = Substitute.For<IAsyncDisposable>();
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(UpdateApplyGateResult.Granted(lease)));
        UpdateService service = await CreateReadyServiceAsync();
        engine.When(e => e.ApplyAndRestart(Arg.Any<UpdateOffer>())).Throw(new InvalidOperationException("updater missing"));

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Failed));
            Assert.That(result.Reason, Is.EqualTo("無法套用更新，請稍後再試。"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        }
        await lease.Received(1).DisposeAsync();
    }

    [Test]
    public async Task ApplyAndRestartAsync_SourceChanged_ReturnsSourceChangedAndSetsIdle() {
        UpdateService service = await CreateReadyServiceAsync();
        feedProvider.GetCustomFeedUrl().Returns("https://other.example.com/feed");

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.SourceChanged));
            Assert.That(result.Reason, Is.EqualTo("更新來源已變更，請重新檢查更新。"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
    }

    [TestCase(UpdatePhase.Idle)]
    [TestCase(UpdatePhase.UpToDate)]
    public async Task ApplyAndRestartAsync_NotReady_ReturnsNotReady(UpdatePhase phase) {
        UpdateService service = CreateService();
        if (phase == UpdatePhase.UpToDate) {
            await service.CheckAsync();
        }

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.NotReady));
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
    }

    [Test]
    public async Task GetApplyAvailability_ReadyAndGateDenies_ReturnsGateReason() {
        UpdateService service = await CreateReadyServiceAsync();
        gate.GetAvailability().Returns(new UpdateApplyAvailability { CanApply = false, Reason = "匯出進行中" });

        UpdateApplyAvailability result = service.GetApplyAvailability();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.CanApply, Is.False);
            Assert.That(result.Reason, Is.EqualTo("匯出進行中"));
        }
    }

    [Test]
    public void GetApplyAvailability_NotReady_CannotApplyWithoutReason() {
        UpdateService service = CreateService();

        UpdateApplyAvailability result = service.GetApplyAvailability();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.CanApply, Is.False);
            Assert.That(result.Reason, Is.Null);
        }
    }

    [Test]
    public void ApplyAvailabilityChanged_GateRaisesEvent_IsForwarded() {
        UpdateService service = CreateService();
        int count = 0;
        service.ApplyAvailabilityChanged += (_, _) => count++;

        gate.AvailabilityChanged += Raise.Event<EventHandler>(gate, EventArgs.Empty);

        Assert.That(count, Is.EqualTo(1));
    }

    [TestCase("https://other.example.com/feed")]
    [TestCase("http://x")]
    public async Task ApplyAndRestartAsync_SourceChangesWhileWaitingForGate_ReturnsSourceChangedAndReleasesLeaseAsync(string newUrl) {
        string? url = null;
        feedProvider.GetCustomFeedUrl().Returns(_ => url);
        IAsyncDisposable lease = Substitute.For<IAsyncDisposable>();
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(_ => {
            url = newUrl;
            return ValueTask.FromResult(UpdateApplyGateResult.Granted(lease));
        });
        IUpdateApplyHook hook = CreateHook(UpdateHookResult.Success);
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();
        UpdateApplyResult retry = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.SourceChanged));
            Assert.That(result.Reason, Is.EqualTo("更新來源已變更，請重新檢查更新。"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
            Assert.That(retry.Status, Is.EqualTo(UpdateApplyStatus.NotReady));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
        await hook.DidNotReceiveWithAnyArgs().BeforeApplyAsync(default);
        await lease.Received(1).DisposeAsync();
    }

    [Test]
    public async Task ApplyAndRestartAsync_FeedProviderThrowsAfterGate_ReturnsFailedRestoresReadyAndReleasesLeaseAsync() {
        bool feedUnavailable = false;
        feedProvider.GetCustomFeedUrl().Returns(_ => feedUnavailable
            ? throw new IOException("settings file is locked")
            : (string?)null
        );
        IAsyncDisposable lease = Substitute.For<IAsyncDisposable>();
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(_ => {
            feedUnavailable = true;
            return ValueTask.FromResult(UpdateApplyGateResult.Granted(lease));
        });
        IUpdateApplyHook hook = CreateHook(UpdateHookResult.Success);
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Failed));
            Assert.That(result.Reason, Is.EqualTo("無法取得自訂更新來源，請稍後再試。"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
        await hook.DidNotReceiveWithAnyArgs().BeforeApplyAsync(default);
        await lease.Received(1).DisposeAsync();
    }

    [TestCase("https://other.example.com/feed")]
    [TestCase("http://x")]
    public async Task ApplyAndRestartAsync_SourceChangesDuringHook_ReturnsSourceChangedAndReleasesLeaseAsync(string newUrl) {
        string? url = null;
        feedProvider.GetCustomFeedUrl().Returns(_ => url);
        IAsyncDisposable lease = Substitute.For<IAsyncDisposable>();
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(UpdateApplyGateResult.Granted(lease)));
        CreateHook(UpdateHookResult.Success, () => url = newUrl);
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();
        UpdateApplyResult retry = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.SourceChanged));
            Assert.That(result.Reason, Is.EqualTo("更新來源已變更，請重新檢查更新。"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Idle));
            Assert.That(retry.Status, Is.EqualTo(UpdateApplyStatus.NotReady));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
        await lease.Received(1).DisposeAsync();
    }

    [Test]
    public async Task ApplyAndRestartAsync_FeedProviderThrowsAfterHook_ReturnsFailedRestoresReadyAndReleasesLeaseAsync() {
        bool feedUnavailable = false;
        feedProvider.GetCustomFeedUrl().Returns(_ => feedUnavailable
            ? throw new IOException("settings file is locked")
            : (string?)null
        );
        IAsyncDisposable lease = Substitute.For<IAsyncDisposable>();
        gate.EnterAsync(Arg.Any<CancellationToken>()).Returns(ValueTask.FromResult(UpdateApplyGateResult.Granted(lease)));
        CreateHook(UpdateHookResult.Success, () => feedUnavailable = true);
        UpdateService service = await CreateReadyServiceAsync();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Failed));
            Assert.That(result.Reason, Is.EqualTo("無法取得自訂更新來源，請稍後再試。"));
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
        }
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
        await lease.Received(1).DisposeAsync();
    }

    private IUpdateApplyHook CreateHook(UpdateHookResult result, Action? onCalled = null) {
        IUpdateApplyHook hook = Substitute.For<IUpdateApplyHook>();
        hook.BeforeApplyAsync(Arg.Any<CancellationToken>()).Returns(_ => {
            onCalled?.Invoke();
            return ValueTask.FromResult(result);
        });
        hooks.Add(hook);
        return hook;
    }

    private static async ValueTask<UpdateApplyGateResult> WaitUntilCancelledAsync(CancellationToken cancellationToken) {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return UpdateApplyGateResult.Granted();
    }
}
