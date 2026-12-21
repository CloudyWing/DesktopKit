namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 要求交給接收端的結果。
/// </summary>
internal enum RelayDisposition {
    /// <summary>
    /// 已交給接收端。
    /// </summary>
    Delivered,

    /// <summary>
    /// 尚未附掛接收端或補送中，已排入佇列。
    /// </summary>
    Queued,

    /// <summary>
    /// 已排入佇列，佇列已滿而丟棄最舊一筆。
    /// </summary>
    QueuedAndDroppedOldest
}

/// <summary>
/// 轉送啟用要求。接收端附掛前收到的要求入佇列，附掛時依序補送；相鄰且沒有參數的要求合併為一筆。
/// </summary>
internal sealed class PendingActivationRelay {
    internal const int MaxPending = 16;

    private readonly Lock gate = new();
    private readonly List<ActivationRequest> queue = [];
    private Action<ActivationRequest>? handler;
    private bool isReplaying;

    internal void Request() {
        Request(ActivationRequest.None);
    }

    internal RelayDisposition Request(ActivationRequest request) {
        Action<ActivationRequest>? current;
        lock (gate) {
            // 補送期間到達的要求一律排在佇列之後，使順序不會顛倒。
            if (handler is null || isReplaying) {
                return Enqueue(request);
            }

            current = handler;
        }

        current(request);
        return RelayDisposition.Delivered;
    }

    internal void Attach(Action newHandler) {
        ArgumentNullException.ThrowIfNull(newHandler);

        AttachRequestHandler(_ => newHandler());
    }

    // 與 Attach(Action) 刻意不同名：同名多載會使傳入 null 的呼叫產生歧義。
    internal void AttachRequestHandler(Action<ActivationRequest> newHandler) {
        if (BeginAttach(newHandler)) {
            Replay();
        }
    }

    /// <summary>
    /// 設定接收端，並在有等待中的要求時標記補送中。回傳 <see langword="true" /> 時，呼叫端必須呼叫 <see cref="Replay" />。
    /// </summary>
    /// <remarks>
    /// 與 <see cref="Replay" /> 分開，是為了讓呼叫端在釋放自己的鎖之後才補送，使補送時呼叫的外部程式碼不在呼叫端的鎖內執行。
    /// 兩次呼叫之間到達的要求因補送中旗標而排在佇列之後，順序不會顛倒。
    /// </remarks>
    internal bool BeginAttach(Action<ActivationRequest> newHandler) {
        ArgumentNullException.ThrowIfNull(newHandler);

        lock (gate) {
            handler = newHandler;
            if (isReplaying || queue.Count == 0) {
                return false;
            }

            isReplaying = true;
            return true;
        }
    }

    internal void Detach() {
        lock (gate) {
            handler = null;
        }
    }

    /// <summary>
    /// 依序補送等待中的要求，只在 <see cref="BeginAttach" /> 回傳 <see langword="true" /> 之後呼叫。
    /// </summary>
    internal void Replay() {
        bool isFinished = false;
        try {
            while (true) {
                ActivationRequest next;
                Action<ActivationRequest> current;
                lock (gate) {
                    // 結束補送與清除旗標在同一個鎖內完成，避免此時到達的要求排入佇列後沒有人補送。
                    if (queue.Count == 0 || handler is null) {
                        isReplaying = false;
                        isFinished = true;
                        return;
                    }

                    next = queue[0];
                    queue.RemoveAt(0);
                    current = handler;
                }

                // 在鎖外呼叫外部程式碼。
                current(next);
            }
        } finally {
            if (!isFinished) {
                lock (gate) {
                    isReplaying = false;
                }
            }
        }
    }

    private RelayDisposition Enqueue(ActivationRequest request) {
        bool isEmpty = request.Arguments.Count == 0 && !request.IsTruncated;
        if (isEmpty && queue.Count > 0) {
            ActivationRequest last = queue[^1];
            if (last.Arguments.Count == 0 && !last.IsTruncated) {
                return RelayDisposition.Queued;
            }
        }

        RelayDisposition result = RelayDisposition.Queued;
        if (queue.Count >= MaxPending) {
            queue.RemoveAt(0);
            result = RelayDisposition.QueuedAndDroppedOldest;
        }

        queue.Add(request);
        return result;
    }
}
