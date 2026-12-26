using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Hosting;

[TestFixture]
public sealed class FileDropCoordinatorTests {
    private static readonly FileDropData Data = new() { Items = [] };
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private List<IFileDropTarget> targets = null!;
    private FileDropCoordinator sut = null!;

    [SetUp]
    public void SetUp() {
        targets = [];
        sut = new FileDropCoordinator(() => [.. targets], NullLogger.Instance);
    }

    [Test]
    public void CanDrop_BeforeAnyHitTestResult_IsTrue() {
        FakeTarget target = Add((_, _) => false);
        target.Gate = new TaskCompletionSource();

        sut.Move(0.5, 0.5);

        Assert.That(sut.CanDrop, Is.True);
        target.Gate.SetResult();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task CanDrop_AfterHitTestResult_FollowsResultAsync(bool isHit) {
        Add((_, _) => isHit);

        sut.Move(0.5, 0.5);
        await sut.WhenIdleAsync();

        Assert.That(sut.CanDrop, Is.EqualTo(isHit));
    }

    [Test]
    public async Task Move_WhileHitTestRunning_KeepsOnlyLatestPositionAsync() {
        FakeTarget target = Add((_, _) => true);
        target.Gate = new TaskCompletionSource();
        sut.Move(0.1, 0.1);
        await target.HitTestStarted.Task;

        sut.Move(0.2, 0.2);
        sut.Move(0.3, 0.3);
        target.Gate.SetResult();
        await sut.WhenIdleAsync();

        Assert.That(target.HitTests, Is.EqualTo(new[] { (0.1, 0.1), (0.3, 0.3) }));
    }

    [Test]
    public async Task Drop_AfterHoverHit_DecidesByDropPositionAsync() {
        FakeTarget target = Add((x, _) => x < 0.5);
        sut.Move(0.1, 0.1);
        await sut.WhenIdleAsync();

        sut.Drop(0.9, 0.9, () => Data);
        await sut.WhenIdleAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(target.Drops, Is.Empty);
            Assert.That(target.HitTests[^1], Is.EqualTo((0.9, 0.9)));
            Assert.That(target.IsDragOver, Is.False);
        }
    }

    [Test]
    public async Task Drop_MultipleTargets_DeliversOnlyToHitTargetAndClearsHighlightAsync() {
        FakeTarget left = Add((x, _) => x < 0.5);
        FakeTarget right = Add((x, _) => x >= 0.5);
        sut.Move(0.2, 0.5);
        await sut.WhenIdleAsync();
        bool leftHighlighted = left.IsDragOver;

        sut.Move(0.8, 0.5);
        await sut.WhenIdleAsync();
        (bool Left, bool Right) afterMove = (left.IsDragOver, right.IsDragOver);
        sut.Drop(0.8, 0.5, () => Data);
        await sut.WhenIdleAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(leftHighlighted, Is.True);
            Assert.That(afterMove, Is.EqualTo((false, true)));
            Assert.That(left.Drops, Is.Empty);
            Assert.That(right.Drops, Is.EqualTo(new[] { Data }));
            Assert.That(right.IsDragOver, Is.False);
        }
    }

    [Test]
    public async Task Leave_WhileHitTestRunning_DiscardsStaleResultAsync() {
        FakeTarget target = Add((_, _) => false);
        target.Gate = new TaskCompletionSource();
        sut.Move(0.5, 0.5);
        await target.HitTestStarted.Task;

        sut.Leave();
        target.Gate.SetResult();
        await sut.WhenIdleAsync();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.CanDrop, Is.True);
            Assert.That(target.IsDragOver, Is.False);
        }
    }

    [Test]
    public async Task Leave_AfterHighlight_ClearsHighlightAsync() {
        FakeTarget target = Add((_, _) => true);
        sut.Move(0.5, 0.5);
        await sut.WhenIdleAsync();

        sut.Leave();
        await sut.WhenIdleAsync();

        Assert.That(target.IsDragOver, Is.False);
    }

    [Test]
    public async Task Reset_WhileDropPending_DoesNotDeliverAsync() {
        FakeTarget target = Add((_, _) => true);
        target.Gate = new TaskCompletionSource();
        sut.Drop(0.5, 0.5, () => Data);
        await target.HitTestStarted.Task;

        sut.Reset();
        target.Gate.SetResult();
        await Task.Delay(100);

        Assert.That(target.Drops, Is.Empty);
    }

    [Test]
    public async Task Drop_TargetThrows_LaterDropsAreStillDeliveredAsync() {
        FakeTarget target = Add((_, _) => true);
        sut.Drop(0.5, 0.5, () => throw new IOException("x"));
        sut.Drop(0.5, 0.5, () => Data);

        await sut.WhenIdleAsync();

        Assert.That(target.Drops, Is.EqualTo(new[] { Data }));
    }

    [Test]
    public async Task Drop_PreviousHandlerStillRunning_DoesNotBlockNextHitTestAsync() {
        FakeTarget target = Add((_, _) => true);
        target.DropGate = new TaskCompletionSource();
        sut.Drop(0.5, 0.5, () => Data);
        await target.DropStarted.Task;

        sut.Move(0.4, 0.4);
        for (int i = 0; i < 100 && !target.IsDragOver; i++) {
            await Task.Delay(10);
        }

        Assert.That(target.IsDragOver, Is.True);
        target.DropGate.SetResult();
    }

    [Test]
    public async Task Reset_WhileDropQueuedForDelivery_DoesNotDeliverItAsync() {
        FakeTarget target = Add((_, _) => true);
        target.DropGate = new TaskCompletionSource();
        int resolved = 0;
        sut.Drop(0.5, 0.5, () => Data);
        await target.DropStarted.Task.WaitAsync(Timeout);
        sut.Drop(0.5, 0.5, () => {
            resolved++;
            return Data;
        });
        await WaitForHitTestAfterQueuedDropsAsync(target);

        sut.Reset();
        target.DropGate.SetResult();
        await Task.Delay(200);

        using (Assert.EnterMultipleScope()) {
            Assert.That(target.Drops, Has.Count.EqualTo(1));
            Assert.That(resolved, Is.Zero);
        }
    }

    [Test]
    public async Task Drop_QueuedTargetRegisteredAgain_DoesNotDeliverToOldInstanceAsync() {
        FakeTarget left = Add((x, _) => x < 0.5);
        FakeTarget right = Add((x, _) => x >= 0.5);
        left.DropGate = new TaskCompletionSource();
        int resolved = 0;
        sut.Drop(0.2, 0.5, () => Data);
        await left.DropStarted.Task.WaitAsync(Timeout);
        sut.Drop(0.8, 0.5, () => {
            resolved++;
            return Data;
        });
        await WaitForHitTestAfterQueuedDropsAsync(right);

        targets.Remove(right);
        FakeTarget replacement = Add((x, _) => x >= 0.5);
        left.DropGate.SetResult();
        await sut.WhenIdleAsync().WaitAsync(Timeout);

        using (Assert.EnterMultipleScope()) {
            Assert.That(right.Drops, Is.Empty);
            Assert.That(replacement.Drops, Is.Empty);
            Assert.That(resolved, Is.Zero);
        }
    }

    [Test]
    public async Task Reset_WhileResolvingPaths_DoesNotDeliverAsync() {
        FakeTarget target = Add((_, _) => true);

        sut.Drop(0.5, 0.5, () => {
            sut.Reset();
            return Data;
        });
        await Task.Delay(200);

        Assert.That(target.Drops, Is.Empty);
    }

    [Test]
    public async Task Reset_PreviousHandlerNeverCompletes_LaterDropIsStillDeliveredAsync() {
        FakeTarget stale = Add((_, _) => true);
        stale.DropGate = new TaskCompletionSource();
        sut.Drop(0.5, 0.5, () => Data);
        await stale.DropStarted.Task.WaitAsync(Timeout);

        sut.Reset();
        targets.Clear();
        FakeTarget current = Add((_, _) => true);
        sut.Drop(0.5, 0.5, () => Data);
        await sut.WhenIdleAsync().WaitAsync(Timeout);

        Assert.That(current.Drops, Is.EqualTo(new[] { Data }));
    }

    // 命中判定逐一執行，排在放開之後的命中判定開始時，先前的放開已排入交付佇列。
    private async Task WaitForHitTestAfterQueuedDropsAsync(FakeTarget target) {
        sut.Move(0.99, 0.99);
        for (int i = 0; i < 500 && !target.HitTests.Contains((0.99, 0.99)); i++) {
            await Task.Delay(10);
        }

        Assert.That(target.HitTests, Does.Contain((0.99, 0.99)));
    }

    private FakeTarget Add(Func<double, double, bool> hit) {
        FakeTarget target = new(hit);
        targets.Add(target);
        return target;
    }

    private sealed class FakeTarget : IFileDropTarget {
        private readonly Func<double, double, bool> hit;

        public FakeTarget(Func<double, double, bool> hit) {
            this.hit = hit;
        }

        public List<(double X, double Y)> HitTests { get; } = [];

        public List<FileDropData> Drops { get; } = [];

        public bool IsDragOver { get; private set; }

        public TaskCompletionSource? Gate { get; set; }

        public TaskCompletionSource? DropGate { get; set; }

        public TaskCompletionSource HitTestStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource DropStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<bool> HitTestAsync(double xRatio, double yRatio) {
            HitTests.Add((xRatio, yRatio));
            HitTestStarted.TrySetResult();
            if (Gate is not null) {
                await Gate.Task;
            }

            return hit(xRatio, yRatio);
        }

        public Task SetDragOverAsync(bool isDragOver) {
            IsDragOver = isDragOver;
            return Task.CompletedTask;
        }

        public async Task DropAsync(FileDropData data) {
            Drops.Add(data);
            DropStarted.TrySetResult();
            if (DropGate is not null) {
                await DropGate.Task;
            }
        }
    }
}
