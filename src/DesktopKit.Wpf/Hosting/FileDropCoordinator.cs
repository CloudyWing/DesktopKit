using CloudyWing.DesktopKit.Core;
using Microsoft.Extensions.Logging;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 決定拖曳中的命中與放開時的派送。不接觸 WPF 物件，事件處理常式呼叫的成員都立即返回。
/// </summary>
/// <remarks>
/// 命中判定與醒目提示依呼叫順序逐一執行，同時至多一個命中判定，排隊期間只保留最新座標。
/// 放開後的派送另有自己的佇列，App 的處理常式耗時不會擋住下一次拖曳。
/// </remarks>
internal sealed partial class FileDropCoordinator {
    private readonly Func<IReadOnlyList<IFileDropTarget>> targets;
    private readonly ILogger logger;
    private readonly Lock gate = new();
    private Task dragQueue = Task.CompletedTask;
    private Task deliveryQueue = Task.CompletedTask;
    private IFileDropTarget? highlighted;
    private (double X, double Y) latest;
    private bool isHitTestQueued;
    private bool? isLastHit;
    private int drag;
    private int epoch;

    internal FileDropCoordinator(Func<IReadOnlyList<IFileDropTarget>> targets, ILogger logger) {
        this.targets = targets;
        this.logger = logger;
    }

    /// <summary>
    /// 取得目前位置是否可放下。這次拖曳還沒有命中結果時視為可放下，放開時另外判斷。
    /// </summary>
    internal bool CanDrop {
        get {
            lock (gate) {
                return isLastHit != false;
            }
        }
    }

    /// <summary>
    /// 取得在目前排入的工作全部結束時完成的工作。
    /// </summary>
    internal async Task WhenIdleAsync() {
        Task current;
        lock (gate) {
            current = dragQueue;
        }

        await current.ConfigureAwait(false);
        lock (gate) {
            current = deliveryQueue;
        }

        await current.ConfigureAwait(false);
    }

    internal void Move(double xRatio, double yRatio) {
        lock (gate) {
            latest = (xRatio, yRatio);
            if (isHitTestQueued) {
                return;
            }

            isHitTestQueued = true;
            int queuedDrag = drag;
            dragQueue = RunAfterAsync(dragQueue, () => HitTestAsync(queuedDrag));
        }
    }

    internal void Leave() {
        lock (gate) {
            EndDrag();
            int queuedEpoch = epoch;
            dragQueue = RunAfterAsync(dragQueue, () => ClearHighlightAsync(queuedEpoch));
        }
    }

    internal void Drop(double xRatio, double yRatio, Func<FileDropData> resolve) {
        lock (gate) {
            EndDrag();
            int queuedEpoch = epoch;
            dragQueue = RunAfterAsync(dragQueue, () => DropAsync(xRatio, yRatio, resolve, queuedEpoch));
        }
    }

    /// <summary>
    /// 捨棄全部尚未交付的工作與狀態，已在執行的處理常式不受影響。目標已全部登出或即將重建時呼叫。
    /// </summary>
    internal void Reset() {
        lock (gate) {
            EndDrag();
            epoch++;
            highlighted = null;
            dragQueue = Task.CompletedTask;
            // 不沿用舊的交付佇列：舊畫面的處理常式可能在等待已失效畫面的對話框或 JS 而永遠不完成，
            // 沿用會讓之後的拖放全部停住。
            deliveryQueue = Task.CompletedTask;
        }
    }

    private void EndDrag() {
        drag++;
        isHitTestQueued = false;
        isLastHit = null;
    }

    private async Task RunAfterAsync(Task previous, Func<Task> operation) {
        await previous.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        try {
            await operation().ConfigureAwait(false);
        } catch (Exception ex) {
            // 佇列不可中斷，例外也不可成為未觀察例外。訊息可能含路徑，只記型別。
            LogDropHandlingFailed(logger, ex.GetType().Name);
        }
    }

    private async Task HitTestAsync(int queuedDrag) {
        double x;
        double y;
        lock (gate) {
            if (queuedDrag != drag) {
                return;
            }

            isHitTestQueued = false;
            (x, y) = latest;
        }

        IFileDropTarget? hit = await FindTargetAsync(x, y).ConfigureAwait(false);
        int currentEpoch;
        lock (gate) {
            if (queuedDrag != drag) {
                return;
            }

            isLastHit = hit is not null;
            currentEpoch = epoch;
        }

        await HighlightAsync(hit, currentEpoch).ConfigureAwait(false);
    }

    private async Task DropAsync(double xRatio, double yRatio, Func<FileDropData> resolve, int queuedEpoch) {
        // 放開位置重新判定，拖曳中的快取不作為結果。
        IFileDropTarget? hit = await FindTargetAsync(xRatio, yRatio).ConfigureAwait(false);
        await ClearHighlightAsync(queuedEpoch).ConfigureAwait(false);
        if (hit is null) {
            return;
        }

        lock (gate) {
            if (queuedEpoch != epoch) {
                return;
            }

            deliveryQueue = RunAfterAsync(deliveryQueue, () => DeliverAsync(hit, resolve, queuedEpoch));
        }
    }

    // 排隊期間可能已重設，或目標已取消登錄，輪到時重查。只停用再啟用其中一個拖放區時不會重設。
    // 解析路徑可能因網路位置而耗時，解析後再查一次。
    private async Task DeliverAsync(IFileDropTarget target, Func<FileDropData> resolve, int queuedEpoch) {
        if (!IsDeliverable(target, queuedEpoch)) {
            return;
        }

        FileDropData data = resolve();
        if (IsDeliverable(target, queuedEpoch)) {
            await target.DropAsync(data).ConfigureAwait(false);
        }
    }

    private bool IsDeliverable(IFileDropTarget target, int queuedEpoch) {
        lock (gate) {
            if (queuedEpoch != epoch) {
                return false;
            }
        }

        return targets().Any(current => ReferenceEquals(current, target));
    }

    private async Task<IFileDropTarget?> FindTargetAsync(double xRatio, double yRatio) {
        foreach (IFileDropTarget target in targets()) {
            try {
                if (await target.HitTestAsync(xRatio, yRatio).ConfigureAwait(false)) {
                    return target;
                }
            } catch (Exception ex) {
                LogDropHandlingFailed(logger, ex.GetType().Name);
            }
        }

        return null;
    }

    private Task ClearHighlightAsync(int queuedEpoch) {
        return HighlightAsync(null, queuedEpoch);
    }

    private async Task HighlightAsync(IFileDropTarget? next, int queuedEpoch) {
        IFileDropTarget? previous;
        lock (gate) {
            if (queuedEpoch != epoch || ReferenceEquals(highlighted, next)) {
                return;
            }

            previous = highlighted;
            highlighted = next;
        }

        if (previous is not null) {
            await previous.SetDragOverAsync(false).ConfigureAwait(false);
        }

        if (next is not null) {
            await next.SetDragOverAsync(true).ConfigureAwait(false);
        }
    }

    [LoggerMessage(EventId = 4012, Level = LogLevel.Warning, Message = "處理檔案拖放失敗（{ExceptionType}）。")]
    private static partial void LogDropHandlingFailed(ILogger logger, string exceptionType);
}
