namespace CloudyWing.DesktopKit.Wpf;

/// <summary>
/// 以具名 Mutex 實作的鎖。Mutex 的擁有執行緒必須是釋放它的執行緒。
/// </summary>
internal sealed class NamedMutexLock : ISingleInstanceLock {
    private readonly Mutex mutex;
    private int isDisposed;

    private NamedMutexLock(Mutex mutex) {
        this.mutex = mutex;
    }

    internal static NamedMutexLock? TryCreate(string name) {
        Mutex mutex = new(true, name, out bool createdNew);
        if (!createdNew) {
            mutex.Dispose();
            return null;
        }

        return new NamedMutexLock(mutex);
    }

    public void Dispose() {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0) {
            return;
        }

        try {
            mutex.ReleaseMutex();
        } catch (ApplicationException) {
            // 在建立 Mutex 以外的執行緒釋放時無法交還擁有權，仍關閉控制代碼，擁有權隨處理序結束而釋放。
        } finally {
            mutex.Dispose();
        }
    }
}
