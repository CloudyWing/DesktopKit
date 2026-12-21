using System.Collections.Concurrent;
using CloudyWing.DesktopKit.Core;
using CloudyWing.DesktopKit.Tests.Support;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace CloudyWing.DesktopKit.Wpf.Tests.Power;

[TestFixture]
public sealed class SleepPreventionGuardTests {
    private const uint Continuous = 0x80000000;
    private const uint SystemRequired = 0x1;
    private const uint DisplayRequired = 0x2;

    private FakeExecutionStateApi api = null!;
    private FakeMonitor monitor = null!;

    [SetUp]
    public void SetUp() {
        api = new FakeExecutionStateApi();
        monitor = new FakeMonitor();
    }

    [Test]
    public async Task Constructor_KeyAlreadyActive_AppliesPreventionAsync() {
        monitor.SetActive("export", true);

        using SleepPreventionGuard sut = CreateSut("export");
        await api.WaitForCallsAsync(1);

        using (Assert.EnterMultipleScope()) {
            Assert.That(api.Calls.Single().Flags, Is.EqualTo(Continuous | SystemRequired));
            Assert.That(sut.IsPreventingSleep, Is.True);
        }
    }

    [Test]
    public async Task KeyActivityChanged_MonitoredKeyBecomesActive_AppliesSystemRequiredOnlyAsync() {
        using SleepPreventionGuard sut = CreateSut("export");

        monitor.Raise("export", true);
        await api.WaitForCallsAsync(1);

        Assert.That(api.Calls.Single().Flags, Is.EqualTo(Continuous | SystemRequired));
    }

    [Test]
    public async Task KeyActivityChanged_KeepDisplayOn_AppliesDisplayAndSystemRequiredAsync() {
        using SleepPreventionGuard sut = CreateSut(keepDisplayOn: true, "export");

        monitor.Raise("export", true);
        await api.WaitForCallsAsync(1);

        Assert.That(api.Calls.Single().Flags, Is.EqualTo(Continuous | SystemRequired | DisplayRequired));
    }

    [Test]
    public async Task KeyActivityChanged_AllMonitoredKeysInactive_ClearsAsync() {
        using SleepPreventionGuard sut = CreateSut("export");
        monitor.Raise("export", true);
        await api.WaitForCallsAsync(1);

        monitor.Raise("export", false);
        await api.WaitForCallsAsync(2);

        using (Assert.EnterMultipleScope()) {
            Assert.That(api.Calls[1].Flags, Is.EqualTo(Continuous));
            Assert.That(sut.IsPreventingSleep, Is.False);
        }
    }

    [Test]
    public async Task KeyActivityChanged_TwoKeysOneStillActive_KeepsPreventionAsync() {
        using SleepPreventionGuard sut = CreateSut("a", "b");
        monitor.Raise("a", true);
        monitor.Raise("b", true);
        await api.WaitForCallsAsync(1);

        monitor.Raise("a", false);
        bool isPreventingAfterFirstKeyEnds = sut.IsPreventingSleep;
        monitor.Raise("b", false);
        await api.WaitForCallsAsync(2);

        // 事件在呼叫端執行緒同步處理，期望狀態在 Raise 返回時已定案；第二把鍵結束後的呼叫是第一次也是唯一一次的清除。
        using (Assert.EnterMultipleScope()) {
            Assert.That(isPreventingAfterFirstKeyEnds, Is.True);
            Assert.That(api.Calls.Select(call => call.Flags), Is.EqualTo(new[] { Continuous | SystemRequired, Continuous }));
            Assert.That(sut.IsPreventingSleep, Is.False);
        }
    }

    [Test]
    public void IsPreventingSleep_ReflectsDesiredState() {
        using SleepPreventionGuard sut = CreateSut("export");
        bool initial = sut.IsPreventingSleep;

        monitor.Raise("export", true);
        bool active = sut.IsPreventingSleep;
        monitor.Raise("export", false);
        bool inactive = sut.IsPreventingSleep;

        using (Assert.EnterMultipleScope()) {
            Assert.That(initial, Is.False);
            Assert.That(active, Is.True);
            Assert.That(inactive, Is.False);
        }
    }

    [Test]
    public async Task KeyActivityChanged_EventsDeliveredOutOfOrder_UsesLatestMonitorStateAsync() {
        using SleepPreventionGuard sut = CreateSut("export");

        // 實際狀態為進行中，但事件以相反的順序送達（先 false 後 true）。
        monitor.SetActive("export", true);
        monitor.RaiseOnly("export", true);
        monitor.RaiseOnly("export", false);
        await api.WaitForCallsAsync(1);

        Assert.That(sut.IsPreventingSleep, Is.True);
    }

    [Test]
    public async Task Dispose_UnsubscribesAndClearsAsync() {
        SleepPreventionGuard sut = CreateSut("export");
        monitor.Raise("export", true);
        await api.WaitForCallsAsync(1);

        sut.Dispose();

        using (Assert.EnterMultipleScope()) {
            Assert.That(monitor.SubscriberCount, Is.EqualTo(0));
            Assert.That(api.Calls.Last().Flags, Is.EqualTo(Continuous));
            Assert.That(sut.IsPreventingSleep, Is.False);
        }
    }

    [Test]
    public async Task RealCoordinator_OperationWithMonitoredKey_PreventsThenReleasesAsync() {
        BusyCoordinator coordinator = new();
        using SleepPreventionGuard sut = new(coordinator, new SleepPreventionOptions { Keys = ["export"] }, api);

        IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "export" });
        await api.WaitForCallsAsync(1);
        await lease.DisposeAsync();
        await api.WaitForCallsAsync(2);

        Assert.That(api.Calls.Select(call => call.Flags), Is.EqualTo(new[] { Continuous | SystemRequired, Continuous }));
    }

    [Test]
    public async Task RealCoordinator_OperationWithOtherKey_DoesNotPreventAsync() {
        BusyCoordinator coordinator = new();
        using SleepPreventionGuard sut = new(coordinator, new SleepPreventionOptions { Keys = ["export"] }, api);

        IOperationLease lease = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "import" });
        bool isPreventingDuringOtherKey = sut.IsPreventingSleep;
        await lease.DisposeAsync();
        await using IOperationLease sentinel = await coordinator.BeginOperationAsync(new BusyOperationOptions { Key = "export" });
        await api.WaitForCallsAsync(1);

        // 哨兵作業的要求是第一個也是唯一的呼叫，表示其他鍵的作業沒有造成任何呼叫。
        using (Assert.EnterMultipleScope()) {
            Assert.That(isPreventingDuringOtherKey, Is.False);
            Assert.That(api.Calls.Select(call => call.Flags), Is.EqualTo(new[] { Continuous | SystemRequired }));
        }
    }

    [TestCaseSource(nameof(InvalidKeys))]
    public void Constructor_InvalidOptions_ThrowsArgumentException(string?[] keys) {
        SleepPreventionOptions options = new() { Keys = keys! };

        Assert.Throws<ArgumentException>(() => new SleepPreventionGuard(monitor, options, api));
    }

    [Test]
    public void Constructor_NullMonitorOrOptions_ThrowsArgumentNullException() {
        using (Assert.EnterMultipleScope()) {
            Assert.Throws<ArgumentNullException>(() => new SleepPreventionGuard(null!, new SleepPreventionOptions { Keys = ["a"] }, api));
            Assert.Throws<ArgumentNullException>(() => new SleepPreventionGuard(monitor, null!, api));
        }
    }

    [Test]
    public async Task Constructor_OptionsMutatedAfterConstruction_DoesNotAffectGuardAsync() {
        List<string> keys = ["export"];
        using SleepPreventionGuard sut = new(monitor, new SleepPreventionOptions { Keys = keys }, api);

        keys.Clear();
        keys.Add("other");
        monitor.Raise("export", true);
        await api.WaitForCallsAsync(1);

        Assert.That(sut.IsPreventingSleep, Is.True);
    }

    [Test]
    public async Task KeyActivityChanged_UnmonitoredKey_IsIgnoredAndApiNotCalledAsync() {
        using SleepPreventionGuard sut = CreateSut("export");

        monitor.Raise("other", true);
        bool isPreventingAfterUnmonitoredKey = sut.IsPreventingSleep;
        monitor.Raise("export", true);
        await api.WaitForCallsAsync(1);

        // 哨兵（被監看的鍵）的要求是第一個也是唯一的呼叫，表示未被監看的鍵沒有造成任何呼叫。
        using (Assert.EnterMultipleScope()) {
            Assert.That(isPreventingAfterUnmonitoredKey, Is.False);
            Assert.That(api.Calls.Select(call => call.Flags), Is.EqualTo(new[] { Continuous | SystemRequired }));
        }
    }

    [Test]
    public async Task Default_NoKeyActive_NeverCallsApiAsync() {
        using SleepPreventionGuard sut = CreateSut("export");
        bool isPreventingInitially = sut.IsPreventingSleep;

        monitor.Raise("export", true);
        await api.WaitForCallsAsync(1);

        // 建構時沒有任何作業，工作者不呼叫；之後第一個要求就是作業開始造成的那一個。
        using (Assert.EnterMultipleScope()) {
            Assert.That(isPreventingInitially, Is.False);
            Assert.That(api.Calls.Select(call => call.Flags), Is.EqualTo(new[] { Continuous | SystemRequired }));
        }
    }

    [Test]
    public async Task KeyActivityChanged_OperationUsesDifferentCaseKey_DoesNotMatchAsync() {
        using SleepPreventionGuard sut = CreateSut("Export");

        monitor.Raise("export", true);
        bool isPreventingAfterDifferentCase = sut.IsPreventingSleep;
        monitor.Raise("Export", true);
        await api.WaitForCallsAsync(1);

        using (Assert.EnterMultipleScope()) {
            Assert.That(isPreventingAfterDifferentCase, Is.False);
            Assert.That(api.Calls.Select(call => call.Flags), Is.EqualTo(new[] { Continuous | SystemRequired }));
        }
    }

    [Test]
    public async Task IsKeyActive_Throws_LogsEvent4884AndKeepsPreviousStateAsync() {
        ListLogger<SleepPreventionGuard> logger = new();
        using SleepPreventionGuard sut = new(monitor, new SleepPreventionOptions { Keys = ["export"] }, api, logger);
        monitor.Raise("export", true);
        await api.WaitForCallsAsync(1);

        monitor.ThrowOnRead = true;
        monitor.RaiseOnly("export", false);

        using (Assert.EnterMultipleScope()) {
            Assert.That(sut.IsPreventingSleep, Is.True);
            Assert.That(logger.Of(LogLevel.Warning).Count(entry => entry.EventId.Id == 4884), Is.EqualTo(1));
        }
    }

    [Test]
    public void Dispose_CalledTwice_DoesNotThrow() {
        SleepPreventionGuard sut = CreateSut("export");

        sut.Dispose();

        Assert.That(() => sut.Dispose(), Throws.Nothing);
    }

    [Test]
    public void KeyActivityChanged_AfterDispose_DoesNotCallApi() {
        SleepPreventionGuard sut = CreateSut("export");

        // Dispose 會等待專用執行緒結束，返回時工作者已不會再呼叫。
        sut.Dispose();
        monitor.Raise("export", true);

        using (Assert.EnterMultipleScope()) {
            Assert.That(api.Calls, Is.Empty);
            Assert.That(sut.IsPreventingSleep, Is.False);
        }
    }

    private static IEnumerable<TestCaseData> InvalidKeys() {
        yield return new TestCaseData((object)Array.Empty<string>()).SetArgDisplayNames("Empty");
        yield return new TestCaseData((object)new string?[] { null }).SetArgDisplayNames("ContainsNull");
        yield return new TestCaseData((object)new[] { "a", " " }).SetArgDisplayNames("ContainsBlank");
    }

    private SleepPreventionGuard CreateSut(params string[] keys) {
        return CreateSut(false, keys);
    }

    private SleepPreventionGuard CreateSut(bool keepDisplayOn, params string[] keys) {
        return new SleepPreventionGuard(monitor, new SleepPreventionOptions { Keys = keys, KeepDisplayOn = keepDisplayOn }, api);
    }

    private sealed class FakeMonitor : IOperationKeyMonitor {
        private readonly HashSet<string> active = new(StringComparer.Ordinal);
        private readonly Lock sync = new();
        private EventHandler<OperationKeyActivityEventArgs>? handlers;

        public bool ThrowOnRead { get; set; }

        public int SubscriberCount => handlers?.GetInvocationList().Length ?? 0;

        public event EventHandler<OperationKeyActivityEventArgs>? KeyActivityChanged {
            add => handlers += value;
            remove => handlers -= value;
        }

        public bool IsKeyActive(string key) {
            if (ThrowOnRead) {
                throw new InvalidOperationException("boom");
            }

            lock (sync) {
                return active.Contains(key);
            }
        }

        public void SetActive(string key, bool isActive) {
            lock (sync) {
                if (isActive) {
                    active.Add(key);
                } else {
                    active.Remove(key);
                }
            }
        }

        // 更新狀態並觸發事件。
        public void Raise(string key, bool isActive) {
            SetActive(key, isActive);
            RaiseOnly(key, isActive);
        }

        // 只觸發事件，不更新狀態。
        public void RaiseOnly(string key, bool isActive) {
            handlers?.Invoke(this, new OperationKeyActivityEventArgs(key, isActive));
        }
    }

    /// <summary>
    /// 測試用的執行需求接縫：記錄每次呼叫的旗標與執行緒，可阻塞第一次呼叫或讓呼叫失敗。
    /// </summary>
    private sealed class FakeExecutionStateApi : IExecutionStateApi {
        private readonly ConcurrentQueue<(uint Flags, Thread Thread)> calls = new();
        private readonly SemaphoreSlim called = new(0);
        private readonly ManualResetEventSlim firstCallGate = new(true);
        private int failuresRemaining;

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

        public bool TrySet(uint flags) {
            calls.Enqueue((flags, Thread.CurrentThread));
            called.Release();
            firstCallGate.Wait();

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
}
