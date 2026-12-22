using CloudyWing.DesktopKit.Core;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Tests.Operations;

[TestFixture]
public sealed class BusyCoordinatorTrackedOperationTests {
    private BusyCoordinator coordinator = null!;

    [SetUp]
    public void SetUpCoordinator() {
        coordinator = new BusyCoordinator();
    }

    [Test]
    public async Task BeginTracked_Registered_AppearsInActivityWithNameAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出資料表結構");

        OperationActivity activity = coordinator.GetActivity();

        using (Assert.EnterMultipleScope()) {
            Assert.That(activity.ActiveOperationCount, Is.EqualTo(1));
            Assert.That(activity.TrackedOperations, Has.Count.EqualTo(1));
            Assert.That(activity.TrackedOperations[0].Id, Is.EqualTo(operation.Id));
            Assert.That(activity.TrackedOperations[0].DisplayName, Is.EqualTo("匯出資料表結構"));
            Assert.That(operation.DisplayName, Is.EqualTo("匯出資料表結構"));
            Assert.That(activity.TrackedOperations[0].Percent, Is.Null);
            Assert.That(activity.TrackedOperations[0].Detail, Is.Null);
            Assert.That(activity.TrackedOperations[0].IsCancellationRequested, Is.False);
        }
    }

    [Test]
    public async Task BeginTracked_MixedWithUntracked_CountsBothAndListsOnlyTrackedInRegistrationOrderAsync() {
        await using IOperationLease untracked = await coordinator.BeginOperationAsync();
        await using ITrackedOperation first = await coordinator.BeginTrackedOperationAsync("第一個");
        await using ITrackedOperation second = await coordinator.BeginTrackedOperationAsync("第二個");

        OperationActivity activity = coordinator.GetActivity();

        using (Assert.EnterMultipleScope()) {
            Assert.That(activity.ActiveOperationCount, Is.EqualTo(3));
            Assert.That(coordinator.ActiveOperationCount, Is.EqualTo(3));
            Assert.That(activity.TrackedOperations.Select(item => item.DisplayName), Is.EqualTo(new[] { "第一個", "第二個" }));
        }
    }

    [Test]
    public async Task ReportProgress_Percent_UpdatesSnapshotAndRaisesActivityChangedAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");
        int raised = 0;
        coordinator.ActivityChanged += (_, _) => raised++;

        operation.ReportProgress(40, "第 10 個資料表");

        TrackedOperationSnapshot snapshot = coordinator.GetActivity().TrackedOperations[0];
        using (Assert.EnterMultipleScope()) {
            Assert.That(snapshot.Percent, Is.EqualTo(40));
            Assert.That(snapshot.Detail, Is.EqualTo("第 10 個資料表"));
            Assert.That(raised, Is.EqualTo(1));
        }
    }

    [TestCase(-5, 0)]
    [TestCase(0, 0)]
    [TestCase(100, 100)]
    [TestCase(150, 100)]
    public async Task ReportProgress_OutOfRange_ClampsToZeroAndHundredAsync(int reported, int expected) {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");

        operation.ReportProgress(reported);

        Assert.That(coordinator.GetActivity().TrackedOperations[0].Percent, Is.EqualTo(expected));
    }

    [Test]
    public async Task ReportProgress_Null_ReturnsToIndeterminateAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");
        operation.ReportProgress(30, "處理中");

        operation.ReportProgress(null);

        TrackedOperationSnapshot snapshot = coordinator.GetActivity().TrackedOperations[0];
        using (Assert.EnterMultipleScope()) {
            Assert.That(snapshot.Percent, Is.Null);
            Assert.That(snapshot.Detail, Is.Null);
        }
    }

    [Test]
    public async Task TryCancel_ActiveOperation_CancelsOnlyThatLeaseTokenAsync() {
        await using ITrackedOperation target = await coordinator.BeginTrackedOperationAsync("目標");
        await using ITrackedOperation other = await coordinator.BeginTrackedOperationAsync("其他");
        int raised = 0;
        coordinator.ActivityChanged += (_, _) => raised++;

        bool result = coordinator.TryCancel(target.Id);

        OperationActivity activity = coordinator.GetActivity();
        using (Assert.EnterMultipleScope()) {
            Assert.That(result, Is.True);
            Assert.That(target.CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(other.CancellationToken.IsCancellationRequested, Is.False);
            Assert.That(activity.TrackedOperations.Single(item => item.Id == target.Id).IsCancellationRequested, Is.True);
            Assert.That(activity.TrackedOperations.Single(item => item.Id == other.Id).IsCancellationRequested, Is.False);
            Assert.That(raised, Is.EqualTo(1));
            Assert.That(coordinator.IsAccepting, Is.True);
        }
    }

    [Test]
    public async Task TryCancel_CallbackThrows_StillRaisesActivityChangedAndRethrowsAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("目標");
        using CancellationTokenRegistration registration = operation.CancellationToken.Register(
            () => throw new InvalidOperationException("callback failure")
        );
        int raised = 0;
        coordinator.ActivityChanged += (_, _) => raised++;

        Assert.Throws<AggregateException>(() => coordinator.TryCancel(operation.Id));

        using (Assert.EnterMultipleScope()) {
            Assert.That(raised, Is.EqualTo(1));
            Assert.That(coordinator.GetActivity().TrackedOperations.Single().IsCancellationRequested, Is.True);
        }
    }

    [Test]
    public void TryCancel_UnknownId_ReturnsFalse() {
        bool result = coordinator.TryCancel(Guid.NewGuid());

        Assert.That(result, Is.False);
    }

    [Test]
    public async Task Dispose_TrackedLease_RemovesFromActivityAndDecrementsCountAsync() {
        ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");
        Guid id = operation.Id;

        await operation.DisposeAsync();

        OperationActivity activity = coordinator.GetActivity();
        using (Assert.EnterMultipleScope()) {
            Assert.That(activity.ActiveOperationCount, Is.EqualTo(0));
            Assert.That(activity.TrackedOperations, Is.Empty);
            Assert.That(coordinator.IsBusy, Is.False);
            Assert.That(coordinator.TryCancel(id), Is.False);
        }
    }

    [Test]
    public async Task ReportProgress_AfterDispose_HasNoEffectAsync() {
        ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");
        await operation.DisposeAsync();
        int raised = 0;
        coordinator.ActivityChanged += (_, _) => raised++;

        operation.ReportProgress(50, "不應出現");

        using (Assert.EnterMultipleScope()) {
            Assert.That(coordinator.GetActivity().TrackedOperations, Is.Empty);
            Assert.That(raised, Is.EqualTo(0));
        }
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task BeginTracked_BlankName_ThrowsArgumentExceptionAsync(string displayName) {
        await Assert.ThrowsAsync<ArgumentException>(async () => await coordinator.BeginTrackedOperationAsync(displayName));
    }

    [Test]
    public async Task BeginTracked_BlankKey_ThrowsArgumentExceptionAsync() {
        await Assert.ThrowsAsync<ArgumentException>(
            async () => await coordinator.BeginTrackedOperationAsync("匯出", new TrackedOperationOptions { Key = "  " })
        );
    }

    [Test]
    public async Task BeginTracked_NullName_ThrowsArgumentNullExceptionAsync() {
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await coordinator.BeginTrackedOperationAsync(null!));
    }

    [Test]
    public async Task BeginTracked_CancelWhileWaitingForKey_ThrowsAndRemovesEntryAsync() {
        await using ITrackedOperation first = await coordinator.BeginTrackedOperationAsync("先到", new TrackedOperationOptions { Key = "同一個鍵" });
        Task<ITrackedOperation> waiting = coordinator.BeginTrackedOperationAsync("後到", new TrackedOperationOptions { Key = "同一個鍵" }).AsTask();
        TrackedOperationSnapshot waitingSnapshot = coordinator.GetActivity().TrackedOperations.Single(item => item.DisplayName == "後到");

        bool cancelled = coordinator.TryCancel(waitingSnapshot.Id);

        Assert.That(cancelled, Is.True);
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await waiting);
        OperationActivity activity = coordinator.GetActivity();
        using (Assert.EnterMultipleScope()) {
            Assert.That(activity.ActiveOperationCount, Is.EqualTo(1));
            Assert.That(activity.TrackedOperations.Select(item => item.Id), Is.EqualTo(new[] { first.Id }));
        }
    }

    [Test]
    public async Task BeginTracked_WaitingForKey_AlreadyListedAsync() {
        await using ITrackedOperation first = await coordinator.BeginTrackedOperationAsync("先到", new TrackedOperationOptions { Key = "同一個鍵" });
        using CancellationTokenSource cancellation = new();
        Task<ITrackedOperation> waiting = coordinator.BeginTrackedOperationAsync("後到", new TrackedOperationOptions { Key = "同一個鍵" }, cancellation.Token).AsTask();

        int listedWhileWaiting = coordinator.GetActivity().TrackedOperations.Count;
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await waiting);
        using (Assert.EnterMultipleScope()) {
            Assert.That(listedWhileWaiting, Is.EqualTo(2));
            Assert.That(coordinator.GetActivity().TrackedOperations, Has.Count.EqualTo(1));
        }
    }

    [Test]
    public async Task ActivityChanged_UntrackedBeginAndEnd_RaisedAsync() {
        int raised = 0;
        coordinator.ActivityChanged += (_, _) => raised++;

        IOperationLease lease = await coordinator.BeginOperationAsync();
        int afterBegin = raised;
        await lease.DisposeAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(afterBegin, Is.EqualTo(1));
            Assert.That(raised, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task StopAccepting_CancelActive_CancelsTrackedTokenAsync() {
        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");

        coordinator.StopAccepting(new StopAcceptingOptions { CancelActiveOperations = true });

        Assert.That(operation.CancellationToken.IsCancellationRequested, Is.True);
    }

    [Test]
    public async Task ActivityChanged_HandlerThrows_OtherHandlersStillCalledAsync() {
        int otherCalls = 0;
        coordinator.ActivityChanged += (_, _) => throw new InvalidOperationException("handler failure");
        coordinator.ActivityChanged += (_, _) => otherCalls++;

        await using ITrackedOperation operation = await coordinator.BeginTrackedOperationAsync("匯出");

        Assert.That(otherCalls, Is.EqualTo(1));
    }
}
