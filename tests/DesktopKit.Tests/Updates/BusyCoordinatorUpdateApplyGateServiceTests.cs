using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Updates;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Updates;

[TestFixture]
public sealed class BusyCoordinatorUpdateApplyGateServiceTests {
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private BusyCoordinator coordinator = null!;
    private IUpdateEngine engine = null!;
    private FakeTimeProvider timeProvider = null!;
    private DesktopKitUpdateOptions options = null!;
    private UpdateService service = null!;
    private Func<BusyCoordinatorUpdateApplyGateOptions?, UpdateService> createService = null!;

    [SetUp]
    public void SetUp() {
        coordinator = new BusyCoordinator();
        engine = Substitute.For<IUpdateEngine>();
        engine.IsInstalled.Returns(true);
        engine.CurrentVersion.Returns("1.0.0");
        engine.CheckAsync(Arg.Any<UpdateSourceSelection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<UpdateOffer?>(new UpdateOffer { Version = "1.2.3" }));
        engine.DownloadAsync(Arg.Any<UpdateOffer>(), Arg.Any<IProgress<int>>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        IUpdateFeedProvider feedProvider = Substitute.For<IUpdateFeedProvider>();
        feedProvider.GetCustomFeedUrl().Returns((string?)null);

        IUpdatePreferenceStore preferenceStore = Substitute.For<IUpdatePreferenceStore>();
        preferenceStore.LoadAutoCheckEnabled().Returns(true);

        timeProvider = new FakeTimeProvider();
        options = new DesktopKitUpdateOptions { ApplyGateTimeout = TimeSpan.FromSeconds(5) };
        createService = gateOptions => new UpdateService(
            engine,
            feedProvider,
            preferenceStore,
            new BusyCoordinatorUpdateApplyGate(coordinator, gateOptions),
            [],
            new UpdateConfiguration("https://github.com/example/app", options),
            timeProvider,
            null
        );
        service = createService(null);
    }

    [TearDown]
    public void TearDown() {
        service.Dispose();
    }

    [Test]
    public async Task ApplyAndRestartAsync_Idle_StartedAsync() {
        await GivenReadyAsync();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Started));
        engine.Received(1).ApplyAndRestart(Arg.Any<UpdateOffer>());
    }

    [Test]
    public async Task ApplyAndRestartAsync_OperationRunningUntilGateTimeout_TimedOutNotBlockedAsync() {
        await GivenReadyAsync();
        IOperationLease operation = await coordinator.BeginOperationAsync();

        Task<UpdateApplyResult> apply = service.ApplyAndRestartAsync();
        AssertGateIsWaiting(apply);
        timeProvider.Advance(TimeSpan.FromSeconds(5));
        UpdateApplyResult result = await apply.WaitAsync(Timeout);
        await operation.DisposeAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.TimedOut));
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
    }

    [Test]
    public async Task ApplyAndRestartAsync_CallerCancels_CancelledAsync() {
        await GivenReadyAsync();
        IOperationLease operation = await coordinator.BeginOperationAsync();
        using CancellationTokenSource cancellation = new();

        Task<UpdateApplyResult> apply = service.ApplyAndRestartAsync(cancellation.Token);
        AssertGateIsWaiting(apply);
        await cancellation.CancelAsync();
        UpdateApplyResult result = await apply.WaitAsync(Timeout);
        await operation.DisposeAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Cancelled));
    }

    [Test]
    public async Task ApplyAndRestartAsync_CoordinatorStoppedBeforeCall_BlockedWithClosingReasonAsync() {
        await GivenReadyAsync();
        coordinator.StopAccepting();

        UpdateApplyResult result = await service.ApplyAndRestartAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Blocked));
            Assert.That(result.Reason, Is.EqualTo("應用程式正在關閉，無法套用更新。"));
        }
    }

    [Test]
    public async Task ApplyAndRestartAsync_CoordinatorStoppedWhileWaiting_BlockedWithClosingReasonAsync() {
        await GivenReadyAsync();
        IOperationLease operation = await coordinator.BeginOperationAsync();

        Task<UpdateApplyResult> apply = service.ApplyAndRestartAsync();
        AssertGateIsWaiting(apply);
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });
        UpdateApplyResult result = await apply.WaitAsync(Timeout);
        await operation.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Blocked));
            Assert.That(result.Reason, Is.EqualTo("應用程式正在關閉，無法套用更新。"));
        }
    }

    [Test]
    public async Task ApplyOnExitAsync_CoordinatorStoppedAndIdle_StartsApplyAsync() {
        options.ApplyUpdateOnExit = true;
        await GivenReadyAsync();
        coordinator.StopAccepting();

        UpdateApplyResult result = await service.ApplyOnExitAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Started));
        engine.Received(1).ApplyOnExit(Arg.Any<UpdateOffer?>());
    }

    [Test]
    public async Task ApplyOnExitAsync_CoordinatorBusy_SkipsApplyAsync() {
        options.ApplyUpdateOnExit = true;
        await GivenReadyAsync();
        IOperationLease operation = await coordinator.BeginOperationAsync();
        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false });

        UpdateApplyResult result = await service.ApplyOnExitAsync();
        await operation.DisposeAsync();

        Assert.That(result.Status, Is.Not.EqualTo(UpdateApplyStatus.Started));
        engine.DidNotReceiveWithAnyArgs().ApplyOnExit(default);
    }

    private async Task GivenReadyAsync() {
        await service.CheckAsync();
        Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Ready));
    }

    // 套用流程在取得獨佔租約的等待之前沒有任何非同步讓出，呼叫回傳時閘門必然已經在等待，不需要輪詢或延遲。
    private void AssertGateIsWaiting(Task<UpdateApplyResult> apply) {
        using (Assert.EnterMultipleScope()) {
            Assert.That(apply.IsCompleted, Is.False);
            Assert.That(service.State.Phase, Is.EqualTo(UpdatePhase.Applying));
        }
    }

    [Test]
    public async Task ApplyAndRestartAsync_WaitEnabledAndBusy_CallsEngineOnlyAfterOperationEndsAsync() {
        await GivenWaitingServiceReadyAsync();
        IOperationLease operation = await coordinator.BeginOperationAsync();
        UpdateApplyAvailability availability = service.GetApplyAvailability();

        Task<UpdateApplyResult> apply = service.ApplyAndRestartAsync();
        AssertGateIsWaiting(apply);
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
        ValueTask<IOperationLease> newOperation = coordinator.BeginOperationAsync();
        bool newOperationStarted = newOperation.IsCompleted;
        await operation.DisposeAsync();
        UpdateApplyResult result = await apply.WaitAsync(Timeout);
        await (await newOperation.AsTask().WaitAsync(Timeout)).DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(availability.CanApply, Is.True);
            Assert.That(newOperationStarted, Is.False);
            Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.Started));
        }
        engine.Received(1).ApplyAndRestart(Arg.Any<UpdateOffer>());
    }

    [Test]
    public async Task ApplyAndRestartAsync_WaitEnabledAndBusyUntilTimeout_TimedOutAsync() {
        await GivenWaitingServiceReadyAsync();
        IOperationLease operation = await coordinator.BeginOperationAsync();

        Task<UpdateApplyResult> apply = service.ApplyAndRestartAsync();
        AssertGateIsWaiting(apply);
        timeProvider.Advance(TimeSpan.FromSeconds(5));
        UpdateApplyResult result = await apply.WaitAsync(Timeout);
        await operation.DisposeAsync();

        Assert.That(result.Status, Is.EqualTo(UpdateApplyStatus.TimedOut));
        engine.DidNotReceiveWithAnyArgs().ApplyAndRestart(default!);
    }

    private async Task GivenWaitingServiceReadyAsync() {
        service.Dispose();
        service = createService(new BusyCoordinatorUpdateApplyGateOptions { WaitForBusyOperations = true });
        await GivenReadyAsync();
    }
}
