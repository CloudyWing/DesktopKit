using System.IO;
using System.Runtime.InteropServices;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 判斷未處理的例外是否為 WebView2 圖形資源遺失造成的已知例外，並限制吞下例外的頻率。
/// </summary>
/// <remarks>
/// 判定可能在 UI 執行緒以外被呼叫，狀態以鎖保護。判定順序為例外型別、載入類例外、堆疊、是否已渲染、頻率。
/// </remarks>
internal sealed class WebViewGraphicsExceptionPolicy {
    internal const int MaxSwallowCount = 3;
    internal const string GraphicsItemTypeName = "Microsoft.Web.WebView2.Wpf.GraphicsItemD3DImage";
    internal const string DirectHelperTypeName = "Microsoft.Web.WebView2.Wpf.Direct3DHelper";

    private static readonly TimeSpan SwallowWindow = TimeSpan.FromSeconds(60);

    private readonly TimeProvider timeProvider;
    private readonly Func<Exception, string?> stackReader;
    private readonly Lock gate = new();
    private readonly Queue<long> swallowTimestamps = new();
    private volatile bool hasRendered;

    internal WebViewGraphicsExceptionPolicy(
        TimeProvider timeProvider,
        Func<Exception, string?>? stackReader = null
    ) {
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.timeProvider = timeProvider;
        this.stackReader = stackReader ?? ExceptionStackReader.GetFirstNonMarshalTypeName;
    }

    /// <summary>
    /// 標記已成功渲染過一次。標記後不會重設。
    /// </summary>
    internal void MarkRendered() {
        hasRendered = true;
    }

    /// <summary>
    /// 判定例外是否可以吞下。只有回傳 <see cref="GraphicsExceptionDecision.Swallow" /> 時才會消耗一次次數。
    /// </summary>
    internal GraphicsExceptionDecision Evaluate(Exception exception) {
        ArgumentNullException.ThrowIfNull(exception);

        List<Exception> chain = Flatten(exception);
        Exception? matched = chain.Find(item => item is ArgumentException or COMException);
        if (matched is null) {
            return GraphicsExceptionDecision.NotMatched;
        }

        if (chain.Exists(item => item is FileNotFoundException or FileLoadException or TypeLoadException or BadImageFormatException)) {
            return GraphicsExceptionDecision.Excluded;
        }

        string? topTypeName = stackReader(matched);
        if (topTypeName is not (GraphicsItemTypeName or DirectHelperTypeName)) {
            return GraphicsExceptionDecision.StackMismatch;
        }

        if (!hasRendered) {
            return GraphicsExceptionDecision.NotYetRendered;
        }

        return TryAcquireSwallowSlot() ? GraphicsExceptionDecision.Swallow : GraphicsExceptionDecision.OverLimit;
    }

    // 依深度優先、由外往內列出例外與全部內層例外（含 AggregateException 的每個內層），並以參考相等排除重複，避免例外圖形成環時無窮迴圈。
    private static List<Exception> Flatten(Exception root) {
        List<Exception> result = [];
        HashSet<Exception> visited = new(ReferenceEqualityComparer.Instance);
        Stack<Exception> pending = new();
        pending.Push(root);
        while (pending.Count > 0) {
            Exception current = pending.Pop();
            if (!visited.Add(current)) {
                continue;
            }

            result.Add(current);
            if (current is AggregateException aggregate) {
                foreach (Exception inner in aggregate.InnerExceptions.Reverse()) {
                    pending.Push(inner);
                }
            } else if (current.InnerException is not null) {
                pending.Push(current.InnerException);
            }
        }

        return result;
    }

    private bool TryAcquireSwallowSlot() {
        lock (gate) {
            long now = timeProvider.GetTimestamp();
            while (swallowTimestamps.Count > 0
                && timeProvider.GetElapsedTime(swallowTimestamps.Peek(), now) >= SwallowWindow
            ) {
                swallowTimestamps.Dequeue();
            }

            if (swallowTimestamps.Count >= MaxSwallowCount) {
                return false;
            }

            swallowTimestamps.Enqueue(now);
            return true;
        }
    }
}
