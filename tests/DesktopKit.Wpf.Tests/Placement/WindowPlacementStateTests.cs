using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Placement;

[TestFixture]
public sealed class WindowPlacementStateTests {
    private static readonly PixelRect Bounds = new(100, 100, 800, 600);

    [Test]
    public void OnStateChanged_MinimizedStartWithSavedMaximized_PendingMaximizeReturnsTrueOnFirstRestore() {
        WindowPlacementState sut = new();
        sut.Initialize(new WindowPlacementSettings { IsMaximized = true });
        sut.SetPendingMaximize();

        bool first = sut.OnStateChanged(PlacementWindowState.Normal);
        bool second = sut.OnStateChanged(PlacementWindowState.Normal);

        using (Assert.EnterMultipleScope()) {
            Assert.That(first, Is.True);
            Assert.That(second, Is.False);
            Assert.That(sut.Snapshot().IsMaximized, Is.False);
        }
    }

    [Test]
    public void OnStateChanged_PendingMaximizeRestoredThenMaximized_RemembersMaximized() {
        WindowPlacementState sut = new();
        sut.Initialize(new WindowPlacementSettings { IsMaximized = true });
        sut.SetPendingMaximize();

        sut.OnStateChanged(PlacementWindowState.Normal);
        sut.OnStateChanged(PlacementWindowState.Maximized);

        Assert.That(sut.Snapshot().IsMaximized, Is.True);
    }

    [Test]
    public void OnStateChanged_NoPendingFlag_NeverRequestsMaximize() {
        WindowPlacementState sut = new();
        sut.Initialize(new WindowPlacementSettings { IsMaximized = true });

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.OnStateChanged(PlacementWindowState.Normal), Is.False);
            Assert.That(sut.OnStateChanged(PlacementWindowState.Normal), Is.False);
        }
    }

    [Test]
    public void OnStateChanged_StillMinimized_KeepsPendingFlag() {
        WindowPlacementState sut = new();
        sut.Initialize(new WindowPlacementSettings { IsMaximized = true });
        sut.SetPendingMaximize();

        bool whileMinimized = sut.OnStateChanged(PlacementWindowState.Minimized);
        bool onRestore = sut.OnStateChanged(PlacementWindowState.Normal);

        using (Assert.EnterMultipleScope()) {
            Assert.That(whileMinimized, Is.False);
            Assert.That(onRestore, Is.True);
        }
    }

    [Test]
    public void OnNormalBounds_Changed_MarksDirtyAndCreatesSnapshot() {
        WindowPlacementState sut = new();
        sut.Initialize(null);

        sut.OnNormalBounds(Bounds, 144, true);
        WindowPlacementSettings snapshot = sut.Snapshot();

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsDirty, Is.True);
            Assert.That((snapshot.Left, snapshot.Top, snapshot.Width, snapshot.Height), Is.EqualTo((100, 100, 800, 600)));
            Assert.That(snapshot.Dpi, Is.EqualTo(144));
        }
    }

    [Test]
    public void OnNormalBounds_SameAsSaved_NotDirty() {
        WindowPlacementState sut = new();
        sut.Initialize(new WindowPlacementSettings { Left = 100, Top = 100, Width = 800, Height = 600, Dpi = 96 });

        sut.OnNormalBounds(Bounds, 96, true);

        Assert.That(sut.IsDirty, Is.False);
    }

    [Test]
    public void OnMaximizedChanged_True_SetsFlagAndKeepsLastNormalBounds() {
        WindowPlacementState sut = new();
        sut.Initialize(null);
        sut.OnNormalBounds(Bounds, 96, true);

        sut.OnStateChanged(PlacementWindowState.Maximized);
        WindowPlacementSettings snapshot = sut.Snapshot();

        using (Assert.EnterMultipleScope()) {
            Assert.That(snapshot.IsMaximized, Is.True);
            Assert.That(snapshot.Width, Is.EqualTo(800));
        }
    }

    [Test]
    public void OnMinimized_KeepsPreviousMaximizedFlagAndBounds() {
        WindowPlacementState sut = new();
        sut.Initialize(null);
        sut.OnNormalBounds(Bounds, 96, true);
        sut.OnStateChanged(PlacementWindowState.Maximized);

        sut.OnStateChanged(PlacementWindowState.Minimized);
        WindowPlacementSettings snapshot = sut.Snapshot();

        using (Assert.EnterMultipleScope()) {
            Assert.That(snapshot.IsMaximized, Is.True);
            Assert.That(snapshot.Left, Is.EqualTo(100));
        }
    }

    [Test]
    public void MarkSaved_ClearsDirty() {
        WindowPlacementState sut = new();
        sut.Initialize(null);
        sut.OnNormalBounds(Bounds, 96, true);

        sut.MarkSaved(sut.Snapshot());

        Assert.That(sut.IsDirty, Is.False);
    }

    [Test]
    public void Initialize_LoadedBounds_UsedUntilNormalObserved() {
        WindowPlacementState sut = new();
        sut.Initialize(new WindowPlacementSettings { Left = 10, Top = 20, Width = 300, Height = 200, Dpi = 96 });

        WindowPlacementSettings before = sut.Snapshot();
        sut.OnNormalBounds(Bounds, 96, true);
        WindowPlacementSettings after = sut.Snapshot();

        using (Assert.EnterMultipleScope()) {
            Assert.That(before.Left, Is.EqualTo(10));
            Assert.That(after.Left, Is.EqualTo(100));
        }
    }

    [Test]
    public void Snapshot_NoBoundsEverObserved_HasNullBoundsAndKeepsFlag() {
        WindowPlacementState sut = new();
        sut.Initialize(new WindowPlacementSettings { IsMaximized = true });

        WindowPlacementSettings snapshot = sut.Snapshot();

        using (Assert.EnterMultipleScope()) {
            Assert.That(snapshot.Left, Is.Null);
            Assert.That(snapshot.Width, Is.Null);
            Assert.That(snapshot.IsMaximized, Is.True);
        }
    }

    [Test]
    public void OnNormalBounds_WhileNotNormalState_IsIgnored() {
        WindowPlacementState sut = new();
        sut.Initialize(null);
        sut.OnNormalBounds(Bounds, 96, true);

        sut.OnNormalBounds(new PixelRect(-32000, -32000, 160, 28), 96, false);

        Assert.That(sut.Snapshot().Left, Is.EqualTo(100));
    }

    [Test]
    public void Snapshot_WhileMinimized_NeverSavesMinimized() {
        WindowPlacementState sut = new();
        sut.Initialize(null);
        sut.OnNormalBounds(Bounds, 96, true);

        sut.OnStateChanged(PlacementWindowState.Minimized);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.Snapshot().IsMaximized, Is.False);
            Assert.That(sut.Snapshot().Left, Is.EqualTo(100));
        }
    }
}
