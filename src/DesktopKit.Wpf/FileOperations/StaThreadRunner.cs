using System.Collections.Concurrent;

namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 在單一專用的 STA 執行緒上依序執行工作；Shell 的 <c>IFileOperation</c> 必須在 STA 執行緒使用。
/// </summary>
/// <remarks>
/// 執行緒在第一次排入工作時才建立，為背景執行緒，不會阻止程序結束。
/// 已開始執行的工作無法取消；尚未開始的工作在取消時不執行。
/// </remarks>
internal sealed class StaThreadRunner {
    private readonly BlockingCollection<Action> queue = [];
    private readonly Lock gate = new();
    private Thread? thread;

    public Task<T> RunAsync<T>(Func<T> work, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(work);

        TaskCompletionSource<T> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        EnsureThread();
        queue.Add(() => {
            if (cancellationToken.IsCancellationRequested) {
                completion.TrySetCanceled(cancellationToken);
                return;
            }

            try {
                completion.TrySetResult(work());
            } catch (Exception exception) {
                completion.TrySetException(exception);
            }
        });

        return completion.Task;
    }

    private void EnsureThread() {
        lock (gate) {
            if (thread is not null) {
                return;
            }

            thread = new Thread(Loop) {
                IsBackground = true,
                Name = "DesktopKit.ShellFileOperation"
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }
    }

    private void Loop() {
        foreach (Action action in queue.GetConsumingEnumerable()) {
            action();
        }
    }
}
