using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CloudyWing.DesktopKit.Core;

/// <summary>
/// <see cref="IBusyCoordinator" /> 的實作，另實作 <see cref="IOperationKeyMonitor" />、<see cref="IOperationTracker" />
/// 與 <see cref="IAcceptingMonitor" />。
/// 所有狀態以單一內部鎖保護，事件與完成通知都在鎖之外觸發。
/// </summary>
public sealed partial class BusyCoordinator : IBusyCoordinator, IOperationKeyMonitor, IOperationTracker, IAcceptingMonitor {
    private readonly Lock sync = new();
    private readonly SemaphoreSlim exclusiveGate = new(1, 1);
    private readonly Dictionary<string, KeyedGate> keyedGates = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, TrackedEntry> trackedEntries = [];
    private readonly ILogger logger;
    private CancellationTokenSource wakeSource = new();
    private CancellationTokenSource cancelSource = new();
    private TaskCompletionSource<bool> exclusiveReleased = CompletedSource();
    private TaskCompletionSource<bool>? operationsDrained;
    private TaskCompletionSource<bool> operationsIdle = CompletedSource();
    private int activeOperations;
    private long trackedSequence;
    private bool exclusiveReserved;
    private bool stopped;

    /// <summary>
    /// 初始化協調器。
    /// </summary>
    /// <param name="logger">記錄器；未傳入時不記錄。</param>
    public BusyCoordinator(ILogger<BusyCoordinator>? logger = null) {
        this.logger = logger ?? NullLogger<BusyCoordinator>.Instance;
    }

    /// <inheritdoc />
    public event EventHandler? BusyChanged;

    /// <inheritdoc />
    public event EventHandler<OperationKeyActivityEventArgs>? KeyActivityChanged;

    /// <inheritdoc />
    public event EventHandler? ActivityChanged;

    /// <inheritdoc />
    public event EventHandler? AcceptingChanged;

    /// <inheritdoc />
    public bool IsBusy {
        get {
            lock (sync) {
                return IsBusyCore();
            }
        }
    }

    /// <inheritdoc />
    public int ActiveOperationCount {
        get {
            lock (sync) {
                return activeOperations;
            }
        }
    }

    /// <inheritdoc />
    public bool IsAccepting {
        get {
            lock (sync) {
                return !stopped;
            }
        }
    }

    // 測試接縫：同鍵許可取得之後、檢查取消與建立租約之前呼叫，帶入該作業的鍵與呼叫端權杖，讓測試辨識取得許可的是哪一個等待者並在這個時間點取消它。
    internal Action<string, CancellationToken>? KeyPermitAcquiredHook { get; set; }

    internal int KeyedGateCount {
        get {
            lock (sync) {
                return keyedGates.Count;
            }
        }
    }

    /// <inheritdoc />
    public bool IsKeyActive(string key) {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        lock (sync) {
            return keyedGates.ContainsKey(key);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IOperationLease> BeginOperationAsync(BusyOperationOptions? options = null, CancellationToken cancellationToken = default) {
        return await BeginCoreAsync(options?.Key, null, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<ITrackedOperation> BeginTrackedOperationAsync(string displayName, TrackedOperationOptions? options = null, CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        TrackedEntry entry = new(Guid.NewGuid(), displayName);
        OperationLease lease = await BeginCoreAsync(options?.Key, entry, cancellationToken).ConfigureAwait(false);
        return new TrackedOperation(this, entry, lease);
    }

    /// <inheritdoc />
    public OperationActivity GetActivity() {
        lock (sync) {
            List<TrackedOperationSnapshot> snapshots = [.. trackedEntries.Values
                .OrderBy(entry => entry.Sequence)
                .Select(entry => new TrackedOperationSnapshot {
                    Id = entry.Id,
                    DisplayName = entry.DisplayName,
                    Percent = entry.Percent,
                    Detail = entry.Detail,
                    IsCancellationRequested = entry.IsCancellationRequested
                })
            ];

            return new OperationActivity {
                ActiveOperationCount = activeOperations,
                TrackedOperations = snapshots
            };
        }
    }

    /// <inheritdoc />
    public bool TryCancel(Guid operationId) {
        CancellationTokenSource? cancellation;
        bool newlyRequested;
        lock (sync) {
            if (!trackedEntries.TryGetValue(operationId, out TrackedEntry? entry)) {
                return false;
            }

            newlyRequested = !entry.IsCancellationRequested;
            entry.IsCancellationRequested = true;
            cancellation = entry.Cancellation;
        }

        // 取消會同步執行已登記的回呼（外部程式碼），不得在鎖內呼叫；作業在鎖外結束時來源可能已釋放。
        // 回呼擲出的例外照常傳給呼叫端，但取消旗標已變更，活動事件仍須通知訂閱者。
        try {
            cancellation?.Cancel();
        } catch (ObjectDisposedException) {
            // 作業恰好結束，來源已由釋放流程處理。
        } finally {
            if (newlyRequested) {
                RaiseActivityChanged();
            }
        }

        return true;
    }

    private async ValueTask<OperationLease> BeginCoreAsync(string? key, TrackedEntry? entry, CancellationToken cancellationToken) {
        if (key is not null && string.IsNullOrWhiteSpace(key)) {
            throw new ArgumentException("鍵不可為空白字串。", nameof(key));
        }

        // 已取消的權杖不登記作業，不論有沒有鍵都不需要進入等待。
        cancellationToken.ThrowIfCancellationRequested();

        KeyedGate? gate;
        CancellationToken wakeToken;
        CancellationToken entryToken = CancellationToken.None;
        CancellationTokenSource leaseCancelSource;
        bool becameBusy;
        bool keyBecameActive = false;

        while (true) {
            Task waitTask;
            CancellationToken waitWakeToken;

            lock (sync) {
                if (stopped) {
                    throw new OperationCanceledException(StoppedMessage);
                }

                if (!exclusiveReserved) {
                    becameBusy = !IsBusyCore();
                    if (activeOperations == 0) {
                        operationsIdle = NewSource();
                    }

                    activeOperations++;
                    gate = key is null ? null : AcquireGateReference(key, out keyBecameActive);
                    if (entry is not null) {
                        // 清單與計數在同一把鎖內變更，取消來源也在這裡建立，登記前被拒絕的路徑不需要釋放。
                        entry.Sequence = ++trackedSequence;
                        entry.Cancellation = new CancellationTokenSource();
                        entryToken = entry.Cancellation.Token;
                        trackedEntries.Add(entry.Id, entry);
                    }

                    wakeToken = wakeSource.Token;
                    leaseCancelSource = cancelSource;
                    break;
                }

                waitTask = exclusiveReleased.Task;
                waitWakeToken = wakeSource.Token;
            }

            using CancellationTokenSource waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                waitWakeToken
            );
            await waitTask.WaitAsync(waitCancellation.Token).ConfigureAwait(false);
        }

        if (becameBusy) {
            RaiseBusyChanged();
        }

        // 鍵事件在鎖之外、狀態已更新之後觸發；之後的失敗路徑與租約釋放會以對應的非進行中事件成對收尾。
        if (keyBecameActive && key is not null) {
            RaiseKeyActivityChanged(key, true);
        }

        RaiseActivityChanged();

        CancellationTokenSource? leaseCancellation = null;
        bool permitAcquired = false;
        try {
            if (gate is not null) {
                using CancellationTokenSource gateCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken,
                    wakeToken,
                    entryToken
                );
                await gate.Semaphore.WaitAsync(gateCancellation.Token).ConfigureAwait(false);
                permitAcquired = true;
                KeyPermitAcquiredHook?.Invoke(key!, cancellationToken);
            }

            // 登記之後、取得租約之前被取消時，放棄登記，不回傳已取消的租約。
            cancellationToken.ThrowIfCancellationRequested();
            entryToken.ThrowIfCancellationRequested();
            leaseCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, leaseCancelSource.Token, entryToken);
            return new OperationLease(this, key, gate, leaseCancellation, entry);
        } catch {
            leaseCancellation?.Dispose();

            // 已取得同鍵許可卻沒有成為租約時，許可必須歸還，否則同鍵的後續作業與排空都會永遠等待。
            if (permitAcquired) {
                gate?.Semaphore.Release();
            }

            if (gate is not null && key is not null && ReleaseGateReference(key)) {
                RaiseKeyActivityChanged(key, false);
            }

            ReleaseOperation(entry);
            throw;
        }
    }

    /// <inheritdoc />
    public async ValueTask<IAsyncDisposable> AcquireExclusiveAsync(CancellationToken cancellationToken = default) {
        CancellationToken wakeToken;
        lock (sync) {
            if (stopped) {
                throw new OperationCanceledException(StoppedMessage);
            }

            wakeToken = wakeSource.Token;
        }

        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, wakeToken);
        await exclusiveGate.WaitAsync(linked.Token).ConfigureAwait(false);

        Task drainedTask;
        bool becameBusy;
        lock (sync) {
            if (stopped) {
                exclusiveGate.Release();
                throw new OperationCanceledException(StoppedMessage);
            }

            becameBusy = !IsBusyCore();
            exclusiveReserved = true;
            exclusiveReleased = NewSource();
            operationsDrained = activeOperations == 0 ? CompletedSource() : NewSource();
            drainedTask = operationsDrained.Task;
        }

        if (becameBusy) {
            RaiseBusyChanged();
        }

        try {
            await drainedTask.WaitAsync(linked.Token).ConfigureAwait(false);

            // 沒有進行中作業時排空工作已完成，WaitAsync 不會檢查權杖；保留之後才發生的取消或停止在這裡補判，放棄保留。
            linked.Token.ThrowIfCancellationRequested();
            return new ExclusiveLease(this);
        } catch {
            ReleaseExclusive();
            throw;
        }
    }

    /// <inheritdoc />
    public void StopAccepting(StopAcceptingOptions? options = null) {
        bool cancelActiveOperations = options?.CancelActiveOperations ?? true;
        CancellationTokenSource wake;
        CancellationTokenSource? cancel = null;
        bool changed;
        lock (sync) {
            changed = !stopped;
            stopped = true;

            // 在鎖內先把來源換成新的，被換下的來源在鎖外取消。停止期間不會有新的等待者連結新來源，
            // 因此恢復之後的協調器不會持有已取消的來源，也不需要恢復流程與取消互相等待。
            wake = wakeSource;
            wakeSource = new CancellationTokenSource();
            if (cancelActiveOperations) {
                cancel = cancelSource;
                cancelSource = new CancellationTokenSource();
            }
        }

        // 取消會同步執行已登記的回呼（外部程式碼），不得在任何鎖內呼叫。
        // 回呼擲出的例外照常傳給呼叫端，但接受狀態已變更，事件仍須通知訂閱者。
        try {
            wake.Cancel();
            cancel?.Cancel();
        } finally {
            if (changed) {
                RaiseAcceptingChanged();
            }
        }
    }

    /// <inheritdoc />
    public void ResumeAccepting() {
        bool changed;
        lock (sync) {
            changed = stopped;
            // 停止時已換成新的來源。只經 StopAccepting(new StopAcceptingOptions { CancelActiveOperations = false }) 停止時，
            // 仍有效的取消來源保留，被它連結的進行中租約日後仍可由 CancelActiveOperations 為 true 的 StopAccepting 取消。
            stopped = false;
        }

        if (changed) {
            RaiseAcceptingChanged();
        }
    }

    /// <inheritdoc />
    public async Task WaitForIdleAsync(CancellationToken cancellationToken = default) {
        while (true) {
            Task waitTask;
            lock (sync) {
                if (activeOperations == 0) {
                    return;
                }

                waitTask = operationsIdle.Task;
            }

            await waitTask.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static string StoppedMessage => "協調器已停止接受新的作業。";

    private static TaskCompletionSource<bool> CompletedSource() {
        TaskCompletionSource<bool> source = NewSource();
        source.SetResult(true);
        return source;
    }

    private static TaskCompletionSource<bool> NewSource() {
        return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private bool IsBusyCore() {
        return activeOperations > 0 || exclusiveReserved;
    }

    // 呼叫端必須持有 sync。
    private KeyedGate AcquireGateReference(string key, out bool becameActive) {
        if (!keyedGates.TryGetValue(key, out KeyedGate? gate)) {
            gate = new KeyedGate();
            keyedGates.Add(key, gate);
        }

        gate.References++;
        becameActive = gate.References == 1;
        return gate;
    }

    // 回傳該鍵的參考數是否由 1 變為 0；呼叫端在鎖之外據此觸發鍵事件。
    private bool ReleaseGateReference(string key) {
        lock (sync) {
            if (keyedGates.TryGetValue(key, out KeyedGate? gate) && --gate.References == 0) {
                keyedGates.Remove(key);
                return true;
            }

            return false;
        }
    }

    private void ReleaseOperation(TrackedEntry? entry = null) {
        TaskCompletionSource<bool>? idle = null;
        TaskCompletionSource<bool>? drained = null;
        bool becameIdle = false;

        lock (sync) {
            activeOperations--;
            if (entry is not null) {
                trackedEntries.Remove(entry.Id);
            }

            if (activeOperations == 0) {
                idle = operationsIdle;
                if (exclusiveReserved) {
                    drained = operationsDrained;
                } else {
                    becameIdle = true;
                }
            }
        }

        idle?.TrySetResult(true);
        drained?.TrySetResult(true);

        // 作業已移出清單，之後 TryCancel 取不到這個來源，可以安全釋放。
        entry?.Cancellation?.Dispose();

        if (becameIdle) {
            RaiseBusyChanged();
        }

        RaiseActivityChanged();
    }

    private void ReportProgress(TrackedEntry entry, int? percent, string? detail) {
        lock (sync) {
            if (!trackedEntries.ContainsKey(entry.Id)) {
                return;
            }

            entry.Percent = percent is null ? null : Math.Clamp(percent.Value, 0, 100);
            entry.Detail = detail;
        }

        RaiseActivityChanged();
    }

    private void RaiseActivityChanged() {
        EventHandler? handlers = ActivityChanged;
        if (handlers is null) {
            return;
        }

        foreach (Delegate handler in handlers.GetInvocationList()) {
            try {
                ((EventHandler)handler)(this, EventArgs.Empty);
            } catch (Exception exception) {
                TryLog(LogActivityHandlerFailed, exception);
            }
        }
    }

    private void ReleaseExclusive() {
        TaskCompletionSource<bool> released;
        bool becameIdle;

        lock (sync) {
            exclusiveReserved = false;
            operationsDrained = null;
            released = exclusiveReleased;
            becameIdle = activeOperations == 0;
        }

        released.TrySetResult(true);
        exclusiveGate.Release();
        if (becameIdle) {
            RaiseBusyChanged();
        }
    }

    private void RaiseBusyChanged() {
        EventHandler? handlers = BusyChanged;
        if (handlers is null) {
            return;
        }

        foreach (Delegate handler in handlers.GetInvocationList()) {
            try {
                ((EventHandler)handler)(this, EventArgs.Empty);
            } catch (Exception exception) {
                TryLog(LogBusyChangedHandlerFailed, exception);
            }
        }
    }

    private void RaiseAcceptingChanged() {
        EventHandler? handlers = AcceptingChanged;
        if (handlers is null) {
            return;
        }

        foreach (Delegate handler in handlers.GetInvocationList()) {
            try {
                ((EventHandler)handler)(this, EventArgs.Empty);
            } catch (Exception exception) {
                TryLog(LogAcceptingHandlerFailed, exception);
            }
        }
    }

    private void RaiseKeyActivityChanged(string key, bool isActive) {
        EventHandler<OperationKeyActivityEventArgs>? handlers = KeyActivityChanged;
        if (handlers is null) {
            return;
        }

        OperationKeyActivityEventArgs args = new(key, isActive);
        foreach (Delegate handler in handlers.GetInvocationList()) {
            try {
                ((EventHandler<OperationKeyActivityEventArgs>)handler)(this, args);
            } catch (Exception exception) {
                TryLog(LogKeyActivityHandlerFailed, exception);
            }
        }
    }

    // 記錄器本身擲出例外時不能中斷事件迴圈，否則呼叫端與後續處理常式都會受影響。
    private static void TryLog(Action<Exception> log, Exception exception) {
        try {
            log(exception);
        } catch (Exception) {
            // 無法再記錄這次失敗，略過。
        }
    }

    [LoggerMessage(EventId = 2301, Level = LogLevel.Warning, Message = "BusyChanged 事件的處理常式擲出例外，已略過。")]
    private partial void LogBusyChangedHandlerFailed(Exception exception);

    [LoggerMessage(EventId = 2302, Level = LogLevel.Warning, Message = "KeyActivityChanged 事件的處理常式擲出例外，已略過。")]
    private partial void LogKeyActivityHandlerFailed(Exception exception);

    [LoggerMessage(EventId = 2303, Level = LogLevel.Warning, Message = "ActivityChanged 事件的處理常式擲出例外，已略過。")]
    private partial void LogActivityHandlerFailed(Exception exception);

    [LoggerMessage(EventId = 2304, Level = LogLevel.Warning, Message = "AcceptingChanged 事件的處理常式擲出例外，已略過。")]
    private partial void LogAcceptingHandlerFailed(Exception exception);

    private sealed class KeyedGate {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);

        public int References { get; set; }
    }

    private sealed class TrackedEntry {
        public TrackedEntry(Guid id, string displayName) {
            Id = id;
            DisplayName = displayName;
        }

        public Guid Id { get; }

        public string DisplayName { get; }

        // 以下成員只在持有 sync 時讀寫。
        public long Sequence { get; set; }

        public int? Percent { get; set; }

        public string? Detail { get; set; }

        public bool IsCancellationRequested { get; set; }

        public CancellationTokenSource? Cancellation { get; set; }
    }

    private sealed class OperationLease : IOperationLease {
        private readonly CancellationToken token;
        private readonly TrackedEntry? entry;
        private BusyCoordinator? owner;
        private string? key;
        private KeyedGate? gate;
        private CancellationTokenSource? cancellation;

        public OperationLease(BusyCoordinator owner, string? key, KeyedGate? gate, CancellationTokenSource cancellation, TrackedEntry? entry) {
            this.owner = owner;
            this.entry = entry;
            this.key = key;
            this.gate = gate;
            this.cancellation = cancellation;
            token = cancellation.Token;
        }

        public CancellationToken CancellationToken => Volatile.Read(ref cancellation) is null
            ? new CancellationToken(canceled: true)
            : token;

        public ValueTask DisposeAsync() {
            BusyCoordinator? coordinator = Interlocked.Exchange(ref owner, null);
            if (coordinator is null) {
                return ValueTask.CompletedTask;
            }

            Interlocked.Exchange(ref gate, null)?.Semaphore.Release();
            string? gateKey = Interlocked.Exchange(ref key, null);
            if (gateKey is not null && coordinator.ReleaseGateReference(gateKey)) {
                coordinator.RaiseKeyActivityChanged(gateKey, false);
            }

            Interlocked.Exchange(ref cancellation, null)?.Dispose();
            coordinator.ReleaseOperation(entry);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class TrackedOperation : ITrackedOperation {
        private readonly BusyCoordinator owner;
        private readonly TrackedEntry entry;
        private readonly OperationLease lease;

        public TrackedOperation(BusyCoordinator owner, TrackedEntry entry, OperationLease lease) {
            this.owner = owner;
            this.entry = entry;
            this.lease = lease;
        }

        public Guid Id => entry.Id;

        public string DisplayName => entry.DisplayName;

        public CancellationToken CancellationToken => lease.CancellationToken;

        public void ReportProgress(int? percent, string? detail = null) {
            owner.ReportProgress(entry, percent, detail);
        }

        public ValueTask DisposeAsync() {
            return lease.DisposeAsync();
        }
    }

    private sealed class ExclusiveLease : IAsyncDisposable {
        private BusyCoordinator? owner;

        public ExclusiveLease(BusyCoordinator owner) {
            this.owner = owner;
        }

        public ValueTask DisposeAsync() {
            Interlocked.Exchange(ref owner, null)?.ReleaseExclusive();
            return ValueTask.CompletedTask;
        }
    }
}
